<div align="center">

<img src="CradleLoader/cl_icon.png" width="128" alt="CradleLoader" />

# CradleLoader

**Alice in Cradle 模组加载器 / Mod loader for Alice in Cradle**

[![License: LGPL v2.1](https://img.shields.io/badge/license-LGPL%202.1-blue.svg)](doc/LICENSE.txt)
[![BepInEx](https://img.shields.io/badge/BepInEx-6.0-9b59b6.svg)](https://docs.bepinex.dev/)
[![Status](https://img.shields.io/badge/status-WIP-orange.svg)]()

<img src="https://access-counter.vercel.app/api/counter?name=AAAA9731" />

[中文](#中文) · [English](#english)

</div>

---

## 中文

CradleLoader 是 Alice in Cradle 的模组加载器，本体是一个 BepInEx 6 插件 `CradleLoader.dll`。
同一份源码分别编译出游戏 0.29j 和 0.30i 两个版本，只支持这两个确切版本。模组引用它，把内容接进游戏原有的界面和系统。

### 核心功能

- **游戏 API**：`CLAPI.Game` 读写游戏状态、取得玩家、地图、物品等原版对象、订阅游戏事件。见 [Game API](doc/GameAPI/README.md)。
- **设置项**：静态字段标上 `[CLSetting]`，就会出现在原版设置界面的模组设置页里（第一页底部的"模组设置"按钮进入，左侧按模组列出，右侧是该模组的设置）。字段本身就是设置值：启动时从配置文件读进字段，
  在设置界面点确认或调用 `CLAPI.Settings.Save()` 时写回 `BepInEx/config/CradleLoader/<模组>.cfg`。设置界面底部有搜索栏。
- **标题画面与游戏内菜单**：`CLAPI.MainMenu.AddButton` 往标题画面加按钮，`CLAPI.MainMenu.AddWindowButton` 加点下后打开窗口的按钮；`CLAPI.Game.Menu.AddCategory` 往 ESC 菜单加分类。
- **模组管理**：模组是 `.cmod` 模组包，放在 `游戏目录\Mods\`，格式见 [模组包](doc/Cmod/README.md)。标题画面的 CradleLoader 入口列出已安装的模组，可以启用、禁用，也可以从 zip 安装；`BepInEx\plugins\` 里的普通 BepInEx 插件也列在那里，可以启用、禁用。都是重启后生效。`CLAPI.Modules` 查询已加载的插件。
- **错误上报**：上报的异常和后台线程、其它插件日志里的异常写进日志，并在标题画面告知本次启动出过的错误（设置"拦截原版错误弹窗"默认开，拦掉原版每次启动都弹的"上次运行出过错误"告知）。
  `CLAPI.Errors` 用于主动上报（`Report`、`Guard`）。
- **自定义物品、插件和技能**：CradleToolkit 里写 `.citem`、`.cplugin`、`.cskill`，玩法写在旁边的 `X.citem.cs` 里（使用、装上、开启、按键触发），图标可以用 Res 里的图；`CLAddonsAPI` 在代码里开关插件和技能。见 [Addons](doc/Addons/README.md)。
- **模组控制台**：设置里打开"模组控制台"后按 `` ` `` 呼出，输入命令测试内容（给物品、装插件、学技能、读写任意静态成员、执行命令文件）；模组用 `[CLCommand]` 加命令。见 [模组控制台](doc/DevConsole/README.md)。
- **本地化**：显示用字符串和原版一样写 `&&key`（单个 `&` 就是字面的 `&`），设置项的名字和说明、主菜单按钮与底部按钮条、ESC 菜单分类名都在显示时按当前语言求值，`CLAPI.Localization.Text` 是同一个求值入口。模组在代码里登记和取文案用 `CLAPI.Localization.Register`、`Get`、`TryGet`、`Contains`，查表时原版优先（key 和原版重名时显示原版的文字，撞 key 的警告在第一次查到时记一条）。
  查 key 时原版文本表优先，原版没有才查 CradleLoader 的文案表；模组的译文写在 `.clang` 里，同样进这张表，原版控件里的 `&&key` 也查得到。
  key 只用字母、数字和下划线（原版解析 `&&key` 只认这三种字符），并带上模组名前缀，如 `mymod_ok`。
- **模组存档数据**：数据类标上 `[CLSaveData("mymod/main", Version = 1)]`，字段就随原版存档一起保存和读取（用游戏自带的 Newtonsoft.Json），`CLAPI.Save.Get<T>()` 取这一局的实例。数据写在 `.aicsave` 原版数据之后，原版读档不受影响；某个模组的数据读不出来时恢复成初始值并提示，不影响存档。
- **模组素材**：包里的 `Res/` 是素材目录。类标上 `[CLResourceFolder]`、静态字段标上 `[CLResource]`，启动时自动填好；
  也可以用 `CLAPI.Res.For(模组 Id)` 挂载目录，取图片、音频、视频和 PXLS。`[CLResource]` 字段和 `Own` 入口取的素材找不到时记错误并用占位对象顶替（设置里的"资源严格模式"改成抛异常）；
  直接调 `Texture`、`Image`、`Audio` 等租约方法时，找不到抛 `ResourceNotFoundException`。见 [模组包](doc/Cmod/README.md)。
- **扩展原版枚举**：`CLAPI.Enums.For<TEnum>()` 给模组内容分配不冲突的枚举值，并让原版的名字解析认得它们。
- **绘图**：`DrawingAPI.CreateSurface(...)` 建一个绘制表面，在屏幕或地图上画路径（填充/描边，矩形等形状都用路径表达）、图片和文字。
- **内容注册工具**（加载器内部用，模组不能直接调用）：各模块共用的注册类扫描和按键注册。见 [Content](doc/Content/README.md)。
- **路径与类型扫描**：`CLAPI.Paths` 给出 CradleLoader 的目录约定，`CLAPI.Types` 扫描插件里的类型。

### 安装

1. 给游戏装 BepInEx 6（Unity Mono 版）。
2. 发布包按游戏版本分开（文件名里的 `aic029` / `aic030`），选和游戏一致的那个，解压到 `BepInEx\`，得到 `BepInEx\plugins\CradleLoader\`（本体）和 `BepInEx\patchers\CradleLoader\`（预加载器，启动时整理模组包）。
3. 模组以 `.cmod` 包的形式放进游戏目录的 `Mods\`（和 `AliceInCradle.exe` 同一层，启动时自动建立）。

游戏版本对不上时 CradleLoader 不启动，并在游戏画面上提示。

### 构建

在仓库根目录建 `aic_path.txt`，只写一行：游戏根目录，也就是含 `AliceInCradle_Data` 的那一层。
编译时的游戏程序集引用和 `deploy.ps1` 的部署目标都读它；游戏版本从这个目录自动识别，决定编译出哪个版本。

```powershell
.\deploy.ps1                                          # 编译并部署到 aic_path.txt 指向的游戏
.\deploy.ps1 -Package                                 # 编译 Release，打包到 dist\
.\deploy.ps1 -AicPath 'D:\另一份游戏'                   # 临时部署到另一份游戏
dotnet build CradleLoader.slnx -p:AicGameDir='D:\另一份游戏'   # 只编译
```

### 仓库结构

- `CradleLoader/`：源码，按功能分文件夹。
- `CradleLoader.Preloader/`：预加载器（BepInEx patcher），启动时在 BepInEx 扫描插件之前整理模组包；`Shared/` 下的源文件同时编进本体。
- `tools/`：开发用的工具。
- `doc/`：文档。`doc/GameAPI/GameAPI-Spec.csv` 是 Game API 的逐成员约定；`doc/research/` 是 0.29 游戏的逆向笔记。

### 相关项目

[CradleToolkit](https://github.com/AAAA9731/CradleToolkit)：Visual Studio 扩展，`.cui`、`.clang`、`.cmap` 等文件的编辑器和代码生成，开发时用，运行时不需要。

### 许可证

[LGPL-2.1](doc/LICENSE.txt)。

---

## English

CradleLoader is a mod loader for Alice in Cradle: a single BepInEx 6 plugin, `CradleLoader.dll`.
One source tree builds separately for game 0.29j and 0.30i; only these exact versions are supported. Mods reference it to plug their content into the game's own UI and systems.
The feature list above links to the documentation (written in Chinese).

**Install** — install BepInEx 6 (Unity Mono) for the game, pick the release package matching your game version (`aic029` / `aic030` in the file name) and extract it into `BepInEx\` (it contains `plugins\CradleLoader\` and the preloader `patchers\CradleLoader\`, which prepares the mod packages at startup). On a version mismatch CradleLoader does not start and shows a notice in game. Mods are `.cmod` packages placed in the game directory's `Mods\` folder; the mod manager on the title screen can also install them from a zip, and enable or disable both mods and ordinary BepInEx plugins (changes apply after a restart).

**Build** — create `aic_path.txt` in the repository root with one line: the game directory that contains `AliceInCradle_Data`. Both the build and `deploy.ps1` read it, and the game version found there decides which version gets built.

```powershell
.\deploy.ps1            # build and deploy
.\deploy.ps1 -Package   # build Release and package into dist\
```

**License** — [LGPL-2.1](doc/LICENSE.txt).
