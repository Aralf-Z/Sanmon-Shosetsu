---
name: project-guidelines
description: 在 Sanmon-Shosetsu 中确定文件存放位置、区分源文件与生成产物，或新增、移动、重命名和审查 Unity 资源时，查阅项目目录、资源命名与加载规范。
---

# Sanmon-Shosetsu 项目规范

按任务查阅仓库根目录下的 `guidelines/`。新增或移动 Unity 资源时，同时核对目录和命名。

| 任务 | 查阅文档 | 核对重点 |
| --- | --- | --- |
| 选择项目目录或查找 Lua、配表的源文件 | [项目根目录](../../../guidelines/project-structure.md) | 区分源文件、同步副本和生成产物，确认哪些内容需要提交 |
| 确定 Unity 资源或脚本的存放位置 | [Unity Assets 目录](../../../guidelines/unity-assets.md) | 从 `client/Assets/` 开始匹配用途，区分成品与基础资源，核对目录大小写和单复数 |
| 命名、改名或排查资源加载问题 | [资源命名与文件格式](../../../guidelines/asset-naming.md) | 按类型核对前缀、扩展名和例外，检查包内预制体重名、收集规则与加载地址 |


- 给出路径建议时写明仓库相对路径和完整文件名。移动或改名时，按“加载与提交”一节保留原 `.meta`，并核对代码、Lua 和配表中的引用。

- 未出现的文件路径或者文件类型，如果对应说明无细则，则需要询问用户添加对应的说明，并修改本skill。