# Unity Assets 目录

以下路径相对 `client/Assets/`。目录按需创建，大小写和单复数按表中写法统一。

| client/Assets/ | 用途 |
| :--- | :--- |
| **GameAsset/** | **游戏加载的成品资源** |
| ├── **Prefab/** | 预制体，按下列用途分目录 |
| │      ├── Character/ | 角色预制体 |
| │      ├── Environment/ | 环境预制体 |
| │      ├── FX/ | 特效预制体 |
| │      ├── UI/ | UI 组件预制体 |
| │      └── Render/ | 相机、灯光和渲染辅助预制体 |
| │      └── ... | 未说明的预制体可根据用途，自行在该路径下新建文件夹 |
| └── **Atlas/** | 图集 |
| │      ├── UI/ | UI图集 |
| │      └── ... | 未说明的图集可根据用途，自行在该路径下新建文件夹 |
| **GameRaw/** | **制作场景、预制体和图集所用的基础资源** |
| ├── **Mesh/** | 三维模型 |
| │      ├── Character/ | 角色模型 |
| │      ├── Environment/ | 环境模型 |
| │      └── ... | 未说明的三维模型可根据用途自行在该路径下新建文件夹 |
| ├── **Material/** | 材质 |
| │      └── Skybox/ | 天空盒材质 |
| │      └── UI/ | UI材质 |
| ├── **Texture/** | 贴图 |
| │      ├── HDRI/ | 环境光和反射贴图 |
| │      └── Noise/ | 噪声和扰动贴图 |
| ├── **Shader/** | 着色器、Shader Graph 和公用 HLSL 文件 |
| ├── **Animation/** | 动画片段、遮罩和动画控制器 |
| │      ├── Character/ | 角色动画 |
| │      ├── Environment/ | 环境动画  |
| │      ├── FX/ | 特效动画  |
| │      ├── UI/ | UI 动画  |
| │      └── ... | 未说明的动画可根据用途，自行在该路径下新建文件夹 |
| ├── **Timeline/** | 过场和剧情演出时间轴 |
| ├── **FX/** | 特效专用贴图、材质和特效图 |
| ├── **Spine/** | 按角色存放骨骼数据、图集描述和配套纹理 |
| ├── **Font/** | 字体文件和 TextMesh Pro 字体资产 |
| ├── **UIRaw/** | UI 原图和切图 |
| └── **Audio/** | 音频资源和混音设置 |
|         ├── BGM/ | 背景音乐 |
|         ├── SFX/ | 音效 |
|         ├── Voice/ | 角色配音 |
|         └── Mixer/ | 混音器和音量分组 |
| **Scenes/** | **启动场景、运行场景和关卡场景** |
| **Settings/** | **输入、相机和渲染设置** |
| ├── Lighting/ | 光照烘焙设置 |
| └── Volume/ | 后处理配置 |
| **Resources/** | **通过 Unity Resources 加载的内置资源** |
| ├── URP/ | URP 渲染管线设置 |
| └── YooAssetSettings.asset | YooAsset 运行设置 |
| **StreamingAssets/** | **随客户端按原文件提供的数据，包括版本和日志配置** |
| ├── tables/ | Luban 生成的 JSON 数据，修改时回到 Excel 源表 |
| ├── lua/ | Lua 同步副本，修改时回到根目录的 `lua/` |
| └── yoo/ | YooAsset 内置资源包，生成内容不提交 |
| **GameConfig/** | **游戏配置代码** |
| └── **Tables/** | 配表代码和扩展工具 |
|         ├── CodeGen/ | Luban 生成的 C# 代码，禁止手改 |
|         ├── Extension/ | 手写配表扩展 |
|         └── ExternalTypeUtil/ | 外部类型转换工具 |
| **GameScripts/** | 游戏业务脚本 |
| **Framework/** | 框架和基础模块 |
| **Editor/** | 编辑器工具和配置 |
| **Plugins/** | 第三方插件 |
| └── Managed/ | 手动引入的托管 DLL |
| **TextMesh Pro/** | TextMesh Pro 配套资源 |
| **Samples/** | 插件示例，不提交 |
| **Temp/** | 临时资源，不提交 |
| **Test/** | 测试目录，不提交 |
| BundleCollectorSetting.asset | YooAsset 收集路径、过滤规则、加载地址和分包设置 |
