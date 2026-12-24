import assert from 'node:assert/strict';
import { execFileSync, spawn } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, realpathSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';

const script = fileURLToPath(new URL('local-delivery.mjs', import.meta.url));
const issue = '00000000-1234-4567-8901-123456789abc';
const git = (cwd, ...args) => execFileSync('git', args, { cwd, encoding: 'utf8' }).trim();
const write = (cwd, file, value) => writeFileSync(join(cwd, file), value);
const read = (cwd, file) => readFileSync(join(cwd, file), 'utf8');

function fixture(t) {
    const parent = realpathSync(tmpdir());
    const dir = mkdtempSync(join(parent, 'sanmon test-'));
    t.after(() => {
        assert.equal(dirname(dir), parent);
        assert.equal(realpathSync(dir), dir);
        rmSync(dir, { recursive: true, force: true, maxRetries: 3 });
    });
    const root = join(dir, 'original');
    git(dir, 'init', '-q', '-b', 'master', root);
    write(root, 'scene', 'original');
    write(root, 'settings', 'original');
    write(root, '.gitignore', '*.cache');
    git(root, 'add', '.');
    git(root, 'commit', '-qm', 'initial');
    const anchor = git(root, 'rev-parse', 'HEAD');
    function task(name, file, snapshotChanges = false) {
        const branch = 'agent/test/' + name;
        const cwd = join(dir, name);
        git(root, 'worktree', 'add', '-q', '-b', branch, cwd, anchor);
        if (snapshotChanges) {
            write(cwd, 'settings', 'private changes');
            git(cwd, 'rm', '-q', 'scene');
            write(cwd, 'personal', 'untracked');
            git(cwd, 'add', '.');
            git(cwd, 'commit', '-qm', 'chore(agent): baseline — uncommitted work from the local directory');
        }
        const base = git(cwd, 'rev-parse', 'HEAD');
        const snapshot = git(cwd, 'commit-tree', 'HEAD^{tree}', '-p', anchor,
            '-m', 'multica: local directory snapshot');
        write(cwd, file, name);
        git(cwd, 'add', '-f', file);
        git(cwd, 'commit', '-qm', 'task change');
        const tip = git(cwd, 'rev-parse', 'HEAD');
        function record(at, tree = snapshot + '^{tree}') {
            const state = git(cwd, 'commit-tree', tree, '-p', snapshot, '-p', at,
                '-m', 'multica: task branch record', '-m', 'Multica-Conversation: ' + issue);
            git(cwd, 'update-ref', 'refs/multica/local-state/' + branch, state);
            return state;
        }
        record(base);
        return { cwd, branch, base, tip, record };
    }
    return { dir, root, task, anchor };
}

function run({ cwd, branch, base, tip }, validator, owner = issue) {
    return new Promise((resolve, reject) => {
        const args = validator === undefined ? ['--', 'git', 'diff', '--check', 'HEAD^', 'HEAD']
            : ['--', process.execPath, '-e', validator];
        const child = spawn(process.execPath, [script, owner, branch, base, tip, ...args], { cwd });
        let output = '';
        child.stdout.on('data', data => output += data);
        child.stderr.on('data', data => output += data);
        child.on('error', reject);
        child.on('close', code => resolve({ code, output }));
    });
}

test('preflight is read-only, publication requires a validator and excludes a stale base', async t => {
    const { root, task, anchor } = fixture(t);
    const a = task('alpha', 'new', true);
    const args = [script, issue, a.branch, a.base, a.tip];
    const output = execFileSync(process.execPath, [...args, '--check'], { cwd: a.cwd, encoding: 'utf8' });
    assert.match(output, /Preflight passed/);
    assert.throws(() => execFileSync(process.execPath, [...args, '--'], { cwd: a.cwd, stdio: 'pipe' }));
    a.record(a.tip);
    await stopped({ ...a, base: anchor }, /runtime snapshot/);
    git(root, 'update-ref', '-d', 'refs/multica/local-state/' + a.branch);
    await stopped(a, /git rev-parse failed/);
    assert.equal(git(root, 'rev-parse', 'HEAD'), anchor);
    assert(!existsSync(join(root, 'new')));
    assert(!existsSync(join(root, '.git', 'sanmon-delivery.lock')));
});

async function stopped(task, reason, validator, owner) {
    const { code, output } = await run(task, validator, owner);
    assert.equal(code, 1, output);
    assert.match(output, reason);
}

test('only the pinned delta lands, with no snapshot ancestry or replay', async t => {
    const { root, task, anchor } = fixture(t);
    const a = task('alpha', '场景 asset', true);
    a.record(a.tip); // Simulate a finished turn, invoked from the original checkout.
    git(root, 'config', 'branch.master.mergeOptions', '--squash');
    const result = await run({ ...a, cwd: root }, `
        const fs = require('node:fs'), assert = require('node:assert/strict');
        assert.equal(fs.readFileSync('场景 asset', 'utf8'), 'alpha');
        assert.equal(fs.readFileSync('settings', 'utf8'), 'original');
        assert.equal(fs.readFileSync('scene', 'utf8'), 'original');
        assert(!fs.existsSync('personal'));
    `);
    assert.equal(result.code, 0, result.output);
    assert.equal(git(root, 'show', '-s', '--format=%P', 'HEAD'), anchor);
    assert.equal(read(root, '场景 asset'), 'alpha');
    assert.equal(git(root, 'status', '--porcelain'), '');
    assert.equal(git(a.cwd, 'rev-parse', 'HEAD'), a.tip);
    await stopped(a, /Already delivered/);
});

test('concurrent deliveries validate one at a time on the latest master', async t => {
    const { task, root, dir } = fixture(t);
    const a = task('alpha', 'a');
    const b = task('beta', 'b');
    const trace = join(dir, 'trace');
    const validator = `
        const fs = require('node:fs'), file = ${JSON.stringify(trace)};
        fs.appendFileSync(file, fs.existsSync('a') && fs.existsSync('b') ? 'both' : 'one');
        setTimeout(() => fs.appendFileSync(file, '!'), 600);
    `;
    const results = await Promise.all([run(a, validator), run(b, validator)]);
    for (const r of results) assert.equal(r.code, 0, r.output);
    assert.equal(read(dir, 'trace'), 'one!both!');
    assert.equal(read(root, 'a'), 'alpha');
    assert.equal(read(root, 'b'), 'beta');
    assert.equal(git(root, 'rev-list', '--count', 'HEAD'), '3');
});

function resume(a) {
    a.record(a.tip);
    write(a.cwd, 'next', 'second turn');
    git(a.cwd, 'add', 'next');
    git(a.cwd, 'commit', '-qm', 'follow-up');
    return { ...a, base: a.tip, tip: git(a.cwd, 'rev-parse', 'HEAD') };
}

test('resumed task needs the full unpublished range, excluding the snapshot', async t => {
    const { task, root, anchor } = fixture(t);
    const first = task('alpha', 'first', true);
    const next = resume(first);
    await stopped(next, /Unverified base/);
    assert.equal(git(root, 'rev-parse', 'HEAD'), anchor);
    const result = await run({ ...next, base: first.base });
    assert.equal(result.code, 0, result.output);
    const delivery = git(root, 'rev-parse', 'HEAD');
    assert.equal(git(root, 'diff', '--name-only', anchor, delivery), 'first\nnext');
    assert.equal(git(root, 'show', '-s', '--format=%P', delivery), anchor);
    git(root, 'revert', '--no-edit', delivery);
    assert.equal(git(root, 'rev-parse', 'HEAD^{tree}'), git(root, 'rev-parse', anchor + '^{tree}'));
});

test('a previously delivered tip can start the next incremental delivery', async t => {
    const { task, root } = fixture(t);
    const first = task('alpha', 'first', true);
    const initial = await run(first);
    assert.equal(initial.code, 0, initial.output);
    const next = resume(first);
    next.record(next.tip);
    const result = await run(next);
    assert.equal(result.code, 0, result.output);
    assert.equal(git(root, 'diff', '--name-only', 'HEAD^', 'HEAD'), 'next');
    assert.equal(read(root, 'first'), 'alpha');
    assert(!existsSync(join(root, 'personal')));
});

test('inconsistent snapshot and record change during validation both stop delivery', async t => {
    const { task, root, anchor } = fixture(t);
    const a = task('alpha', 'first', true);
    a.record(a.base, anchor + '^{tree}');
    await stopped(a, /Unknown snapshot/);
    const updated = a.record(a.tip);
    a.record(a.base);
    const args = ['-C', root, 'update-ref', 'refs/multica/local-state/' + a.branch, updated];
    await stopped(a, /record changed during validation/,
        `require('node:child_process').execFileSync('git', ${JSON.stringify(args)})`);
    assert.equal(git(root, 'rev-parse', 'HEAD'), anchor);
    assert(!existsSync(join(root, 'first')));
});

test('master conflict and snapshot overlap never enter a merge state', async t => {
    const { root, task } = fixture(t);
    const a = task('alpha', 'scene');
    const b = task('beta', 'settings', true);
    write(root, 'scene', 'other delivery');
    git(root, 'commit', '-qam', 'concurrent change');
    const before = git(root, 'rev-parse', 'HEAD');
    await stopped(a, /conflict: scene/);
    await stopped(b, /conflict: settings/);
    assert.equal(git(root, 'rev-parse', 'HEAD'), before);
    assert.equal(read(root, 'scene'), 'other delivery');
    assert.equal(git(root, 'status', '--porcelain'), '');
    assert(!existsSync(join(root, '.git', 'MERGE_HEAD')));
});

test('dirty target retains staged edits, unstaged deletions and untracked files', async t => {
    const { root, task, anchor } = fixture(t);
    const a = task('alpha', 'new');
    write(root, 'draft', 'private');
    await stopped(a, /Dirty target/);
    write(root, 'settings', 'staged');
    git(root, 'add', 'settings');
    rmSync(join(root, 'scene'));
    const status = git(root, 'status', '--porcelain');
    await stopped(a, /Dirty target/);
    assert.equal(git(root, 'status', '--porcelain'), status);
    assert.equal(git(root, 'show', ':settings'), 'staged');
    assert.equal(read(root, 'draft'), 'private');
    assert(!existsSync(join(root, 'scene')));
    assert.equal(git(root, 'rev-parse', 'HEAD'), anchor);
});

test('rejects wrong owner, changed source, ignored collision and wrong target branch', async t => {
    const { root, task, anchor } = fixture(t);
    const a = task('alpha', 'editor.cache');
    await stopped(a, /Unknown Multica/, undefined, issue.replace(/^0/, 'a'));
    await stopped({ ...a, tip: '1'.repeat(40) }, /Source branch moved/);
    write(root, 'editor.cache', 'local cache');
    await stopped(a, /Existing path/);
    git(root, 'branch', '-m', 'other');
    await stopped(a, /must be master/);
    assert.equal(git(root, 'rev-parse', 'HEAD'), anchor);
    assert.equal(read(root, 'editor.cache'), 'local cache');
});

test('failed validation, modified candidate and new user edits block publication', async t => {
    const { root, task, anchor } = fixture(t);
    const a = task('alpha', 'new');
    await stopped(a, /Validation failed/, 'process.exit(7)');
    await stopped(a, /changed candidate/, "require('fs').writeFileSync('scene', 'oops')");
    await stopped(a, /Dirty target/, `require('fs').writeFileSync(${JSON.stringify(join(root, 'scene'))}, 'editing')`);
    assert.equal(git(root, 'rev-parse', 'HEAD'), anchor);
    assert.equal(read(root, 'scene'), 'editing');
    assert(!existsSync(join(root, 'new')));
    assert(!existsSync(join(root, '.git', 'sanmon-delivery.lock')));
});
