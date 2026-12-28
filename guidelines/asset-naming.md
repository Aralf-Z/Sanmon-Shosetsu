# 资源命名与文件格式

自制资源统一使用 **`前缀_主体-用途.扩展名`**。主体必填，用途、变体和序号按需添加。

- 单词只用小写英文字母和数字。前缀后用一个下划线 `_`，单词之间用短横线 `-`，同组序号从 `01` 开始。
- 同一对象沿用同一主体名，如 `sk_forest-wolf.fbx`、`mat_forest-wolf.mat`、`pb_forest-wolf.prefab`。
- 每个文件只用一个前缀。UI 预制体用 `ui_`，粒子预制体用 `ps_`，其他预制体用 `pb_`。插件、工具生成文件和固定加载名保留原名。

| 资源类型 | 前缀 | 文件格式 | 命名示例 |
| --- | --- | --- | --- |
| 通用预制体 | `pb_` | `.prefab` | `pb_forest-wolf.prefab` |
| 静态模型 | `sm_` | `.fbx` | `sm_stone-bridge.fbx` |
| 骨骼模型 | `sk_` | `.fbx` | `sk_forest-wolf.fbx` |
| 材质 | `mat_` | `.mat` | `mat_forest-wolf.mat` |
| 贴图 | `t_` | `.png`、`.tga`、`.exr`、`.hdr` | `t_forest-wolf-normal.png` |
| 着色器 | `s_` | `.shader` | `s_water-ripple.shader` |
| Shader Graph | `sg_` | `.shadergraph` | `sg_water-foam.shadergraph` |
| 动画片段 | `a_` | `.anim`、`.fbx` | `a_forest-wolf-run.anim` |
| 动画控制器 | `ac_` | `.controller` | `ac_forest-wolf.controller` |
| 时间轴 | `tl_` | `.playable` | `tl_boss-intro.playable` |
| 粒子预制体 | `ps_` | `.prefab` | `ps_fire-hit.prefab` |
| UI 预制体 | `ui_` | `.prefab` | `ui_battle-hud.prefab` |
| UI 切图 | `ui_` | `.png` | `ui_btn-confirm-pressed.png` |
| UI 图集 | `at_` | `.spriteatlas`、`.spriteatlasv2` | `at_skill-icon.spriteatlas` |
| Spine 骨骼数据 | `sp_` | `.json`、`.skel.bytes` | `sp_forest-wolf.json` |
| 字体 | `font_` | `.ttf`、`.otf` | `font_title-bold.ttf` |
| 音乐、音效、配音 | `ad_` | `.ogg`、`.wav`、`.mp3` | `ad_sfx-sword-hit-01.wav` |
| 关卡场景 | `sc_` | `.unity` | `sc_forest-pass.unity` |
| ScriptableObject| `so_` | `.asset` | `so_room-enemy-wave.asset` |

- 贴图用末尾词标明用途，如 `-basecolor`、`-normal`、`-ao`。音频在 `ad_` 后用 `bgm-`、`sfx-`、`voice-` 区分音乐、音效和配音。
- Spine 骨骼数据、图集描述和纹理共用同一主名，如 `sp_forest-wolf.json`、`sp_forest-wolf.atlas.txt`、`sp_forest-wolf.png`。

**加载与提交**

- 同一资源包内的预制体文件名必须唯一。加载地址取不含扩展名的文件名，如 `pb_enemy.prefab` 对应 `pb_enemy`。UI 表的 `asset` 字段同样填写加载地址。
- 图集、音频等资源需要按名称单独加载时，在 `BundleCollectorSetting.asset` 中配置收集规则。
- 在 Unity 内移动或改名，保留原 `.meta` 并随资源提交。改名时同步更新代码、Lua 和配表中的加载地址。
