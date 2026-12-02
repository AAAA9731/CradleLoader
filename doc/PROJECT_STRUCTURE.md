# CradleLoader 项目结构

CradleLoader 现在由一个 BepInEx 插件核心和十一个普通 DLL 组件组成。只有 `CradleLoader.dll`
声明 `BepInPlugin`；其他程序集由核心的组件宿主发现并按生命周期驱动。

| 项目 | 输出 | 职责 |
| --- | --- | --- |
| `CradleLoader` | `CradleLoader.dll` | 唯一插件入口、公共 API、基础异常/日志捕获、组件/诊断契约、游戏绑定与基础设施；不引用任何组件项目 |
| `CradleLoader.UI` | `CradleLoader.UI.dll` | 模块化 UI、PUI、设置和模组管理界面 |
| `CradleLoader.Res` | `CradleLoader.Res.dll` | 原始资源加载、挂载、缓存与 PixelLiner 资源 |
| `CradleLoader.Lang` | `CradleLoader.Lang.dll` | `.plang` 本地化注册与解析 |
| `CradleLoader.Magic` | `CradleLoader.Magic.dll` | 自定义魔法能力模块；不再承载 PEVT 源码 |
| `CradleLoader.Addons` | `CradleLoader.Addons.dll` | 自定义物品、插件与技能的定义、目录、IoC、状态/Modifier 运行时及原版游戏投影 |
| `CradleLoader.Map` | `CradleLoader.Map.dll` | 当前地图编辑、首版 TMAP/`.pmap` 创建与切换、热重载和调试能力 |
| `CradleLoader.Diagnostics` | `CradleLoader.Diagnostics.dll` | 高级诊断引擎：错误归因与去重、报告、会话哨兵、卡死看门狗及致命错误聚合 |
| `CradleLoader.Save` | `CradleLoader.Save.dll` | 模组存档能力边界 |
| `CradleLoader.Event` | `CradleLoader.Event.dll` | PEVT 的 Text、Syntax、Binding、Flow、静态诊断、运行时组件与内置事件内容 |
| `CradleLoader.Particles` | `CradleLoader.Particles.dll` | 自定义粒子与特效能力边界 |
| `CradleLoader.AI` | `CradleLoader.AI.dll` | `.pai` 行为树运行时、Actor/NPC 适配、`.pnpc` 自定义 NPC 与热重载 |

## 依赖和加载规则

- 组件不得声明 `BepInPlugin`，入口继承 `CradleLoader.Components.CLComponent`。
- `CradleLoader` 不引用任何组件项目；所有运行时组件只从外层依赖 Core。Core 在组件加载前安装 Unity、AppDomain 与 BepInEx 基础错误捕获，并提供有限缓冲和降级日志；`CradleLoader.Diagnostics` 在 `Bootstrap` 阶段注册高级后端、接收早期错误并启用归因、报告、哨兵与看门狗。依赖方向仍为 `CradleLoader.Diagnostics -> CradleLoader`。
- `CradleLoader` 从插件目录和 `libs` 目录加载 `CradleLoader*.dll`，先发现全部程序集，再按
  `Order` 调用 `Awake`、`Start`、`Update`、`LateUpdate` 和逆序 `Shutdown`。
- `CradleLoader.Event` 双目标构建：游戏运行时使用 `netstandard2.1` 并依赖 Core；`netstandard2.0` 兼容目标只编译纯 PEVT 前端，供 net472 的 CradleLoaderTools 引用。
- 发布布局中 `CradleLoader.dll` 位于 `BepInEx/plugins/CradleLoader/`，十一个组件和第三方依赖位于
  `BepInEx/plugins/CradleLoader/libs/`。

## 仓库目录

- `CradleLoader` 与十一个 `CradleLoader*` 目录：各自指向同名私有 GitHub 仓库的 Git submodule。
- `CradleLoader.Network`：已接入的 Git submodule，仓库尚无工程，暂不参与解决方案与部署。
- `CradleLoader/doc/design`：Game API 的边界与设计说明。
- `CradleLoader/doc/specs`：Game API v3、v4 表格规格。
- `CradleLoader.Magic/doc/design`：CradleLoader.Magic 的设计规范与实现说明。
- `CradleLoader.Event/doc/design`：CradleLoader.Event / PEVT 的设计、实施文档和阶段契约。
- `CradleLoader.AI/CradleLoader.AI.Authoring`：可供编辑器复用的 `.pai` / `.pnpc` 文档、序列化与校验项目。
- `doc/design`：聚合仓库级设计和实施文档。
- `doc/artifacts`：历史分析、预览和生成产物。
- `build`：共享 MSBuild 配置；部署脚本位于解决方案同级。

```powershell
git submodule update --init --recursive
dotnet build .\CradleLoader.slnx
.\deploy.ps1 -AicPath 'D:\Games\AliceInCradle'
.\deploy.ps1 -AicPath 'D:\Games\AliceInCradle' -Package
```
