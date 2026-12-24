# 将 Multica 任务交付到本机 Unity 工程

适用于同一台机器上的本地工作树。原仓库的主工作目录必须检出 `master`，Unity 工程位于 `client`。已用 Windows PowerShell 5.1、Git for Windows 2.45.1 和 Node.js 24 验证。脚本只用 Node.js 内置模块。

## 何时执行

- Multica 允许不同任务在独立工作树并行开发。任务起点可能包含用户未提交文件、修改和删除。续轮也可能重放新的本地改动。每轮记录启动消息中的完整起点。
- 在任务工作树显式提交本轮代码后即可调用脚本。Multica 在本轮结束时记录分支交付。如果已有提交，未提交的余下改动不随分支交付。如果没有提交，平台在结束时才收集改动，本轮脚本无法提前验证该提交。
- 本说明和 `client/AGENTS.md` 随代码进入主干后，读取该指引并有写权限的 Unity 任务会在回复前调用脚本。其他任务需在任务说明中指定「交付前按 tools/local-delivery.md 验证并串行合入本机 master」。旧工作树可能缺少指引。未安装平台回调、钩子或常驻进程。
- 沙箱只允许写任务目录和指定临时目录时，只做预检。正式交付需要能写原工作目录、共享 `.git` 和临时目录的本地执行环境。任务分支可在该环境稍后交付。先核对分支仍指向已验证的提交。

## 在任务工作树调用

在仓库根目录运行。检查 `git diff`，确保待交付的任务修改已提交，且不包含运行时文件和用户内容。按下表选取 `$base`，不要用当前 `master`、`HEAD^` 或猜测的分叉点替代。

| 任务状态 | 交付起点 |
| --- | --- |
| 首轮开发 | 启动消息中的完整起点 |
| 上轮已合入 | 核对主干交付记录中的任务 UUID、分支和 `Task-Tip`。三者均匹配且交付仍生效时，使用与 `Task-Tip` 一致的本轮起点 |
| 历次改动均未合入 | 核对首轮起点、快照和全部待交付提交。快照未变且区间内只有该任务的线性提交时，使用首轮起点，一次交付全部改动 |
| 起点不明、快照重放、交付已回退或无法确认前序改动 | 停止并报告，不要跳过前序提交 |

```powershell
$issue = (Get-Content -Raw .multica/daemon_task_context.json | ConvertFrom-Json).issue_id
$branch = git branch --show-current
$base = '<按上表核对的 40 位交付起点 SHA>'
$tip = git rev-parse HEAD
git diff --stat $base $tip
node tools/local-delivery.mjs $issue $branch $base $tip --check
if ($LASTEXITCODE -ne 0) { throw '预检失败，停止交付' }
```

`--check` 只读检查来源、主干和路径，不加锁、不执行验证、不合并。正式交付必须传入可信、前台执行、失败返回非零的验证程序。以下命令适合交付该工具本身。Unity 任务应替换 `--` 后的程序和参数，运行对应的编译或测试，工程路径使用候选目录下的 `client`。不向验证程序传递原工程路径。

```powershell
node tools/local-delivery.mjs $issue $branch $base $tip -- node --test tools/local-delivery.test.mjs
if ($LASTEXITCODE -ne 0) { throw '交付停止，请检查输出和原目录状态' }
```

## 首次从本机任务分支启用

SG-3 的首轮提交 `cec4440` 包含交付脚本和任务指引，尚未合入原工程。首次启用须从首轮起点 `0ca2351` 开始，包含后续修订。由用户自行处理原工程中的改动后，在有写权限的原仓库根目录运行。先将下方 `$tip` 填为 SG-3 最新交付评论中的完整提交号。以下命令直接读取固定提交中的脚本，无需切换分支或复制文件到原工程。

```powershell
$issue = '01a2a223-9bde-7661-8671-dc668e771bd1'
$branch = 'agent/agent/sg-3'
$base = '0ca23519ba8e62cd74f24d65c8544927de44a053'
$tip = '<SG-3 交付提交的 40 位 SHA>'
if ($tip -notmatch '^[0-9a-f]{40}$' -or (git rev-parse "refs/heads/$branch") -ne $tip) { throw '来源不符' }
$script = git show "${tip}:tools/local-delivery.mjs"
if ($LASTEXITCODE -ne 0 -or !$script) { throw '无法读取脚本' }
$script | node --input-type=module - $issue $branch $base $tip --check
if ($LASTEXITCODE -ne 0) { throw '预检失败' }
$script | node --input-type=module - $issue $branch $base $tip -- node --test tools/local-delivery.test.mjs
if ($LASTEXITCODE -ne 0) { throw '交付停止，请检查原目录状态' }
```

## 保护范围

1. 脚本从共享 Git 目录定位主工作目录，核对 `refs/multica/local-state/<分支>` 的会话 UUID、记录树和快照。首次交付要求起点文件树与快照一致，记录端点位于交付区间内（含两端）。增量交付要求主干有对应的交付记录，记录端点为起点或交付提交。来源不明、区间含合并或平台基线、验证期间记录变化时均停止。
2. 正式交付独占 `.git/sanmon-delivery.lock`。等待超过 120 秒就退出。锁只协调本工具。交付期间请暂停原目录的手工编辑、Git 操作及 Unity 资源写入。
3. 暂存、未暂存、删除、未跟踪、隐藏索引变更或未完成的 Git 操作均阻止合入。忽略的缓存可以保留，新增文件不得覆盖已有路径。任务与用户快照或当前主干改动同一路径时，即使改动行不同也停止。
4. 脚本用 `git merge-tree` 在对象库生成候选树，核对相对主干的路径、文件模式和对象 ID 与任务增量一致。交付提交只有当前主干一个父提交，不引入任务基线历史。验证在临时本地克隆中执行。验证程序可访问本机资源，请只运行可信命令。
5. 验证通过且候选目录干净后，脚本重新检查来源、工作区和主干，再用 `git merge --ff-only --no-squash --no-autostash --no-overwrite-ignore` 更新原目录。成功后在原工程 `client` 中验收。失败时不自动清理原目录。验证失败可能留下未被分支引用的 Git 对象。

## 停止与回退

- 交付失败时，记录错误、起点和提交号。运行 `git status` 和 `git log -1 --format=%B` 确认实际状态。若快进已发生，检查提交中的 `Task-Tip`，不要重复交付。锁超时先核对锁中 PID 和任务，确认所有交付进程已退出后才由维护者清理遗留锁。
- 用户改动由用户自行处理。路径冲突或来源不明时，在确认干净的新任务基线上重新制作任务改动并验证。不要自动暂存、还原、stash 或重置原目录。
- 需要撤销时，先确认原目录处于干净的 `master`、没有并发交付，并核对 `Task-Tip`。经授权后在原目录运行 `git revert <本机交付提交号>`，再执行相同验证。使用脚本输出的主干提交号。发生冲突时停止并报告。
