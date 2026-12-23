// Run from the task worktree or the original checkout. Only the final fast-forward
// may change the original branch, index or working files.
import { spawnSync } from 'node:child_process';
import { closeSync, existsSync, lstatSync, mkdtempSync, openSync, realpathSync,
    rmSync, unlinkSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, dirname, join } from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';

function requireThat(condition, message) {
    if (!condition) throw new Error(message);
}

function git(cwd, ...args) {
    const result = spawnSync('git', ['--no-optional-locks', '--no-replace-objects', ...args],
        { cwd, encoding: 'utf8', maxBuffer: 32 * 1024 * 1024 });
    if (result.error) throw result.error;
    requireThat(result.status === 0, `git ${args[0]} failed: ${result.stderr || result.stdout}`);
    return result.stdout.trimEnd();
}

function originalCheckout() {
    for (const key of ['GIT_DIR', 'GIT_COMMON_DIR', 'GIT_WORK_TREE', 'GIT_INDEX_FILE',
        'GIT_OBJECT_DIRECTORY', 'GIT_ALTERNATE_OBJECT_DIRECTORIES', 'GIT_NAMESPACE']) {
        requireThat(!process.env[key], `Unexpected Git override: ${key}`);
    }
    const common = realpathSync(git('.', 'rev-parse', '--path-format=absolute', '--git-common-dir'));
    const root = dirname(common);
    requireThat(basename(common) === '.git' &&
        realpathSync(git(root, 'rev-parse', '--show-toplevel')) === root,
        'Cannot identify the original checkout');
    return root;
}

function targetHead(root) {
    requireThat(git(root, 'symbolic-ref', 'HEAD') === 'refs/heads/master', 'Target must be master');
    return git(root, 'rev-parse', 'HEAD');
}

function checkTarget(root) {
    for (const name of ['MERGE_HEAD', 'CHERRY_PICK_HEAD', 'REVERT_HEAD', 'rebase-apply',
        'rebase-merge', 'sequencer', 'BISECT_START', 'index.lock']) {
        requireThat(!existsSync(join(root, '.git', name)), `Git operation in progress: ${name}`);
    }
    requireThat(!/(^|\0)[Sa-z] /.test(git(root, 'ls-files', '-v', '-z')),
        'Target has skip-worktree or assume-unchanged files');
    const status = git(root, 'status', '--porcelain', '--untracked-files=all', '--ignore-submodules=none');
    requireThat(!status, `Dirty target, preserve user changes: ${status.split('\n')[0]}`);
    return targetHead(root);
}

function checkSource(root, { issue, branch, base, tip }, master) {
    const ref = 'refs/heads/' + branch;
    git(root, 'check-ref-format', ref);
    requireThat(git(root, 'rev-parse', '--verify', ref) === tip, 'Source branch moved');
    const record = git(root, 'rev-parse', '--verify', 'refs/multica/local-state/' + branch);
    const [subject, parents, tree, owner, otherOwner] = git(root, 'show', '-s',
        '--format=%s%n%P%n%T%n%(trailers:key=Multica-Conversation,valueonly)', record).split('\n');
    const [snapshot, recordedTip, extra] = parents.split(' ');
    requireThat(subject === 'multica: task branch record' && owner === issue && !otherOwner &&
        recordedTip && !extra, 'Unknown Multica owner or delivery range');
    const [anchor, snapshotTree, label] = git(root, 'show', '-s', '--format=%P%n%T%n%s', snapshot).split('\n');
    requireThat(/^[0-9a-f]{40}$/.test(anchor) && tree === snapshotTree &&
        label === 'multica: local directory snapshot',
        'Unknown snapshot format');
    git(root, 'merge-base', '--is-ancestor', anchor, master);
    git(root, 'merge-base', '--is-ancestor', base, tip);
    const fork = git(root, 'merge-base', '--all', tip, master);
    git(root, 'merge-base', '--is-ancestor', fork, base);
    const range = base + '..' + tip;
    requireThat(!git(root, 'rev-list', '--merges', range) &&
        !git(root, 'log', '--format=%H', '--grep=^chore(agent): baseline', '--grep=^multica:', range),
        'Range contains a merge or runtime snapshot');
    checkBase(root, { issue, branch, base, tip }, master, { anchor, snapshotTree, recordedTip });
    return { anchor, snapshot, record };
}

function checkBase(root, { issue, branch, base, tip }, master, { anchor, snapshotTree, recordedTip }) {
    // A resumed turn can start at an unpublished task commit. Delivering only
    // the new turn could silently omit dependencies from earlier turns.
    const [baseParents, baseTree, baseLabel = ''] = git(root, 'show', '-s', '--format=%P%n%T%n%s', base).split('\n');
    const initial = baseTree === snapshotTree && (base === anchor ||
        (baseParents === anchor && baseLabel.startsWith('chore(agent): baseline')));
    if (initial) {
        // While this turn runs the record still points to its starting commit.
        git(root, 'merge-base', '--is-ancestor', base, recordedTip);
        git(root, 'merge-base', '--is-ancestor', recordedTip, tip);
    } else {
        const previous = git(root, 'log', '-1', '--first-parent', '--format=%B',
            '--fixed-strings', '--grep=Task-Tip: ' + base, master).split('\n');
        requireThat((recordedTip === base || recordedTip === tip) &&
            previous[0] === 'Local delivery ' + branch && previous.includes('Multica-Conversation: ' + issue) &&
            previous.includes('Task-Tip: ' + base), 'Unverified base: check for unpublished earlier turns');
    }
}

function names(root, from, to) {
    return git(root, 'diff', '--no-renames', '--name-only', '-z', from, to, '--').split('\0').filter(Boolean);
}

function checkPaths(root, { base, tip }, master, { anchor, snapshot }) {
    const paths = names(root, base, tip);
    const reserved = new Set([...names(root, anchor, snapshot), ...names(root, base, master)]
        .map(path => path.toLowerCase()));
    requireThat(paths.length, 'Empty task delta');
    for (const path of paths) {
        requireThat(!/^(AGENTS\.md$|\.multica\/)/i.test(path), 'Runtime files in task delta');
        requireThat(!reserved.has(path.toLowerCase()), `Snapshot or master conflict: ${path}`);
    }
    // Ignored Unity caches need not be clean, but no addition may replace an
    // ignored file, directory, or a path reached through a symlink.
    const added = git(root, 'diff', '--no-renames', '--diff-filter=A', '--name-only', '-z',
        base, tip, '--').split('\0').filter(Boolean);
    for (const path of added) {
        let current = root;
        for (const part of path.split('/')) {
            current = join(current, part);
            const stat = lstatSync(current, { throwIfNoEntry: false });
            if (!stat) break;
            requireThat(stat.isDirectory() && current !== join(root, path), `Existing path: ${path}`);
        }
    }
}

function candidateCommit(root, { issue, branch, base, tip }, master) {
    const tree = git(root, 'merge-tree', '--write-tree', '--merge-base=' + base, master, tip);
    // Reject any implicit rename, resolution, mode or blob outside the exact delta.
    const delta = (a, b) => git(root, 'diff', '--raw', '-z', '--no-abbrev', '--no-renames', a, b, '--');
    requireThat(delta(master, tree) === delta(base, tip), 'Candidate differs from task delta');
    const message = `Local delivery ${branch}\n\nMultica-Conversation: ${issue}\nTask-Base: ${base}\nTask-Tip: ${tip}`;
    return git(root, 'commit-tree', tree, '-p', master, '-m', message);
}

function validate(root, candidate, command) {
    const parent = realpathSync(tmpdir());
    const temp = mkdtempSync(join(parent, 'sanmon-validate-'));
    try {
        git(root, 'clone', '--quiet', '--shared', '--no-checkout', root, temp);
        git(temp, 'checkout', '--quiet', '--detach', candidate);
        const result = spawnSync(command[0], command.slice(1), { cwd: temp, stdio: 'inherit' });
        if (result.error) throw result.error;
        requireThat(result.status === 0, 'Validation failed');
        requireThat(git(temp, 'rev-parse', 'HEAD') === candidate &&
            !git(temp, 'status', '--porcelain', '--untracked-files=all'), 'Validation changed candidate');
    } finally {
        requireThat(dirname(temp) === parent && realpathSync(temp) === temp, 'Unsafe temporary directory');
        rmSync(temp, { recursive: true, force: true, maxRetries: 3 });
    }
}

async function acquire(lock) {
    const deadline = Date.now() + 120000;
    while (true) {
        try {
            return openSync(lock, 'wx');
        } catch (error) {
            if (error.code !== 'EEXIST') throw error;
            requireThat(Date.now() < deadline, `Delivery lock timeout: ${lock}`);
            await delay(250);
        }
    }
}

function inspect(root, task) {
    const master = targetHead(root);
    const source = checkSource(root, task, master);
    console.log(`Verified issue ${task.issue}, snapshot ${source.snapshot}`);
    requireThat(checkTarget(root) === master, 'Target moved during preflight');
    requireThat(!git(root, 'log', '-1', '--format=%H', '--fixed-strings', '--grep=Task-Tip: ' + task.tip,
        master), 'Already delivered');
    checkPaths(root, task, master, source);
    return { master, record: source.record };
}

async function deliver() {
    const [issue, branch, base, tip, separator, ...command] = process.argv.slice(2);
    const checkOnly = separator === '--check' && !command.length;
    requireThat(/^[a-f0-9]{8}(-[a-f0-9]{4}){3}-[a-f0-9]{12}$/.test(issue) &&
        /^agent\/[^/]+\/.+/.test(branch) && [base, tip].every(id => /^[0-9a-f]{40}$/.test(id)) &&
        base !== tip && (checkOnly || (separator === '--' && command[0])),
        'Usage: node tools/local-delivery.mjs ISSUE_UUID agent/NAME/TASK BASE_SHA TIP_SHA (--check | -- VALIDATOR [ARGS...])');
    const task = { issue, branch, base, tip };
    const root = originalCheckout();
    console.log(`Target ${root} (master), source ${branch} ${base}..${tip}`);
    if (checkOnly) {
        const { master } = inspect(root, task);
        console.log(`Preflight passed on ${master}. No validation or publication performed.`);
        return;
    }
    const lock = join(root, '.git', 'sanmon-delivery.lock');
    const fd = await acquire(lock);
    try {
        writeFileSync(fd, JSON.stringify({ pid: process.pid, ...task }));
        const { master, record } = inspect(root, task);
        const candidate = candidateCommit(root, task, master);
        console.log(`Validating ${candidate} on ${master}`);
        validate(root, candidate, command);
        const source = checkSource(root, task, master);
        requireThat(source.record === record, 'Multica record changed during validation');
        checkPaths(root, task, master, source);
        requireThat(checkTarget(root) === master, 'Target moved during validation');
        git(root, 'merge', '--ff-only', '--no-squash', '--no-autostash', '--no-overwrite-ignore', candidate);
        console.log(`Fast-forwarded master ${master} -> ${candidate}`);
        requireThat(checkTarget(root) === candidate, 'Inspect master after fast-forward');
    } finally {
        closeSync(fd);
        unlinkSync(lock);
    }
}

deliver().catch(error => {
    console.error('Delivery stopped:', error.message);
    process.exitCode = 1;
});
