<div align="center">

<img src="CradleLoader/cl_icon.png" width="128" alt="CradleLoader" />

# CradleLoader

**Mod loader for Alice in Cradle**

[Download](https://cradleofstella.com/) · [Documentation](https://doc.cradleofstella.com/)

[![License: LGPL v2.1](https://img.shields.io/badge/license-LGPL%202.1-blue.svg)](doc/LICENSE.txt)
[![BepInEx](https://img.shields.io/badge/BepInEx-6.0-9b59b6.svg)](https://docs.bepinex.dev/)

<img src="https://access-counter.vercel.app/api/counter?name=AAAA9731" />

</div>

---

[English](#english) · [简体中文](#简体中文)

## English

CradleLoader is a mod loader for Alice in Cradle: a single BepInEx 6 plugin, `CradleLoader.dll`.
One source tree builds separately for game 0.29j and 0.30i; only these exact versions are supported. Mods reference it to plug their content into the game's own UI and systems.

### Core features

- **Game API**: `CLAPI.Game` reads and writes game state, gets the player, maps, items and other vanilla objects, and subscribes to game events. See [Game API](doc/GameAPI/README.md).
- **Settings**: mark a static field with `[CLSetting]` and it shows up on the mod settings page of the vanilla settings screen (opened with the "Mod settings" button at the bottom of the first page; mods are listed on the left, the selected mod's settings on the right). The field itself holds the value: it is read from the config file at startup,
  and written back to `BepInEx/config/CradleLoader/<mod>.cfg` when you confirm in the settings screen or call `CLAPI.Settings.Save()`. The settings screen has a search bar at the bottom.
- **Title screen and in-game menu**: `CLAPI.MainMenu.AddButton` adds a button to the title screen, `CLAPI.MainMenu.AddWindowButton` adds a button that opens a window; `CLAPI.Game.Menu.AddCategory` adds a category to the ESC menu.
- **Mod management**: mods are `.cmod` mod packages placed in `<game folder>\Mods\`; see [Mod packages](doc/Cmod/README.md) for the format. The CradleLoader entry on the title screen lists installed mods, which can be enabled, disabled or installed from a zip; ordinary BepInEx plugins in `BepInEx\plugins\` are listed there too and can be enabled or disabled. Changes take effect after a restart. `CLAPI.Modules` queries loaded plugins.
- **Error reporting**: reported exceptions, and exceptions from background threads and other plugins' logs, are written to the log, and the title screen lists the errors from this launch (the setting "Block vanilla error popup", on by default, suppresses the vanilla "an error occurred last time" notice shown on every launch).
  `CLAPI.Errors` is for reporting explicitly (`Report`, `Guard`).
- **Custom items, plugins and skills**: write `.citem`, `.cplugin`, `.cskill` in CradleToolkit, with gameplay in a `X.citem.cs` next to it (use, equip, enable, key trigger); icons can use images from Res. `CLAddonsAPI` turns plugins and skills on and off from code. See [Addons](doc/Addons/README.md).
- **Mod console**: after enabling "Mod console" in settings, press `` ` `` to open it and type commands to test content (give items, equip plugins, learn skills, read and write any static member, run command files); mods add commands with `[CLCommand]`. See [Mod console](doc/DevConsole/README.md).
- **Localization**: display strings use `&&key` like vanilla (a single `&` is a literal `&`); setting names and descriptions, main menu buttons and the bottom button bar, and ESC menu category names are all evaluated in the current language when displayed, and `CLAPI.Localization.Text` is the same entry point. Mods register and fetch strings in code with `CLAPI.Localization.Register`, `Get`, `TryGet`, `Contains`; lookups prefer vanilla (when a key collides with a vanilla one, the vanilla text is shown, and a warning about the collision is logged the first time it is looked up).
  A key is looked up in the game's text table first, and only in CradleLoader's string table if vanilla does not have it; mod translations are written in `.clang` and go into the same table, so `&&key` in vanilla controls finds them too.
  Keys use only letters, digits and underscores (vanilla only recognizes these three kinds of characters when parsing `&&key`) and carry the mod name as a prefix, e.g. `mymod_ok`.
- **Mod save data**: mark a data class with `[CLSaveData("mymod/main", Version = 1)]` and its fields are saved and loaded together with the vanilla save (using the game's bundled Newtonsoft.Json); `CLAPI.Save.Get<T>()` gets the instance for the current playthrough. The data is written after the vanilla data in `.aicsave`, so vanilla loading is unaffected; when a mod's data cannot be read, it is reset to its initial values with a notice, and the save is unaffected.
- **Mod resources**: `Res/` in the package is the resource folder. Mark a class with `[CLResourceFolder]` and static fields with `[CLResource]`, and they are filled in at startup;
  you can also mount the folder with `CLAPI.Res.For(modId)` and get images, audio, video and PXLS. When a resource requested through a `[CLResource]` field or the `Own` entry point is missing, an error is logged and a placeholder object is used instead (the "Strict resource mode" setting makes it throw);
  calling lease methods such as `Texture`, `Image`, `Audio` directly throws `ResourceNotFoundException` when the resource is missing. See [Mod packages](doc/Cmod/README.md).
- **Extending vanilla enums**: `CLAPI.Enums.For<TEnum>()` allocates non-conflicting enum values for mod content and makes vanilla name parsing recognize them.
- **Drawing**: `DrawingAPI.CreateSurface(...)` creates a drawing surface that draws paths (fill/stroke; rectangles and other shapes are all expressed as paths), images and text on screen or on the map.
- **Content registration helpers** (used inside the loader; mods cannot call them directly): registrar class scanning and keyed registration shared by the modules. See [Content](doc/Content/README.md).
- **Paths and type scanning**: `CLAPI.Paths` gives CradleLoader's folder conventions, `CLAPI.Types` scans types in plugins.

### Installation

1. Download the CradleLoader ZIP from [cradleofstella.com](https://cradleofstella.com/). It is built for one game version (0.30i; `aic030` in the file name) and includes BepInEx 6.
2. Close the game and extract the whole ZIP into the game folder, the one that contains `AliceInCradle.exe`, replacing existing files. This gives `BepInEx\plugins\CradleLoader\` (the loader) and `BepInEx\patchers\CradleLoader\` (the preloader, which prepares mod packages at startup).
3. Mods go as `.cmod` packages into `Mods\` in the game folder (created automatically at startup) and are managed with the **CradleLoader** button on the title screen.

When the game version does not match, CradleLoader does not start and shows a notice on the game screen.

At startup CradleLoader reads the latest version number from cradleofstella.com and shows a notice on the title screen when a newer version is out. Nothing is downloaded or installed automatically; the **Check for updates** setting turns the check off.

### Building

Create `aic_path.txt` in the repository root with a single line: the game root folder, the one that contains `AliceInCradle_Data`.
Both the game assembly references at build time and the deploy target of `deploy.ps1` read it; the game version is detected from this folder and decides which version gets built.

```powershell
.\deploy.ps1                                          # build and deploy to the game in aic_path.txt
.\deploy.ps1 -Package                                 # build Release and package into dist\
.\deploy.ps1 -AicPath 'D:\another game copy'          # deploy to another game copy for this run
dotnet build CradleLoader.slnx -p:AicGameDir='D:\another game copy'   # build only
```

### Repository layout

- `CradleLoader/`: source, one folder per feature.
- `CradleLoader.Preloader/`: the preloader (BepInEx patcher), which prepares mod packages at startup before BepInEx scans plugins; the source files under `Shared/` are also compiled into the loader.
- `tools/`: development tools.
- `doc/`: documentation. `doc/GameAPI/GameAPI-Spec.csv` is the per-member contract of the Game API; `doc/research/` holds reverse-engineering notes on game 0.29.

### Related projects

- [CradleToolkit](https://github.com/AAAA9731/CradleToolkit): extensions for Visual Studio and VS Code with project templates, editors and code generation for `.cui`, `.clang`, `.cmap` and the other mod files. Used during development, not needed at runtime. Install it from the editor's extension marketplace.
- [CradleNoels](https://github.com/AAAA9731/CradleNoels): a multiplayer mod built on CradleLoader.
- [Documentation](https://doc.cradleofstella.com/): guides and API reference for making mods.

### License

[LGPL-2.1](doc/LICENSE.txt).

---

## 简体中文

CradleLoader 是《Alice in Cradle》的模组加载器：它是一个 BepInEx 6 插件，即单个文件 `CradleLoader.dll`。
同一份源码分别构建适用于游戏 0.29j 和 0.30i 的版本，且仅支持这两个确切版本。模组通过引用它，把自己的内容接入游戏原有的界面与系统。

### 核心功能

- **游戏 API**：`CLAPI.Game` 可以读取和修改游戏状态，获取玩家、地图、物品及其他原版对象，并订阅游戏事件。参见 [游戏 API](doc/GameAPI/README.md)。
- **设置**：为静态字段标注 `[CLSetting]`，它就会出现在原版设置界面的模组设置页面中（通过第一页底部的 "Mod settings"（模组设置）按钮打开；左侧列出模组，右侧显示所选模组的设置）。字段本身即保存数值：启动时从配置文件读取，并在设置界面中确认或调用 `CLAPI.Settings.Save()` 时写回 `BepInEx/config/CradleLoader/<mod>.cfg`。设置界面底部有搜索栏。
- **标题画面与游戏内菜单**：`CLAPI.MainMenu.AddButton` 在标题画面上添加按钮，`CLAPI.MainMenu.AddWindowButton` 添加一个用于打开窗口的按钮；`CLAPI.Game.Menu.AddCategory` 在 ESC 菜单中添加分类。
- **模组管理**：模组是 `.cmod` 模组包，放在 `<游戏目录>\Mods\` 中，格式参见 [模组包](doc/Cmod/README.md)。标题画面上的 CradleLoader 条目会列出已安装的模组，可以启用、禁用，或从 zip 压缩包安装。放在 `BepInEx\plugins\` 中的普通 BepInEx 插件也会列在此处，同样可以启用或禁用。更改在重启后生效。`CLAPI.Modules` 可查询已加载的插件。
- **错误报告**：被报告的异常，以及后台线程和其他插件日志中的异常，都会写入日志；标题画面会列出本次启动的错误。设置项 "Block vanilla error popup"（屏蔽原版错误弹窗）默认开启，可屏蔽原版每次启动时都会显示的 "an error occurred last time" 提示。
  `CLAPI.Errors` 用于主动报告（`Report`、`Guard`）。
- **自定义物品、插件与技能**：在 CradleToolkit 中编写 `.citem`、`.cplugin`、`.cskill`，并在旁边的 `X.citem.cs` 中编写玩法逻辑（使用、装备、启用、按键触发）；图标可使用 Res 中的图片。`CLAddonsAPI` 可通过代码启用和关闭插件及技能。参见 [附加内容](doc/Addons/README.md)。
- **模组控制台**：在设置中启用 "Mod console"（模组控制台）后，按 `` ` `` 键打开，并输入命令来测试内容（给予物品、装备插件、学习技能、读写任意静态成员、运行命令文件）；模组可用 `[CLCommand]` 添加命令。参见 [模组控制台](doc/DevConsole/README.md)。
- **本地化**：显示字符串使用与原版相同的 `&&key` 写法（单个 `&` 为普通字符）；设置项名称与描述、标题画面按钮和底部按钮栏、ESC 菜单分类名称，都会在显示时按当前语言求值。`CLAPI.Localization.Text` 是同一入口。模组可在代码中用 `CLAPI.Localization.Register`、`Get`、`TryGet`、`Contains` 注册和获取字符串；查找时优先使用原版（当键与原版冲突时，显示原版文本，并在首次查找时记录一条冲突警告）。
  查找某个键时，先查游戏的文本表，只有原版没有该键时才查 CradleLoader 的字符串表；模组译文写在 `.clang` 中并进入同一张表，因此原版控件中的 `&&key` 也能找到它们。
  键只能使用字母、数字和下划线（原版解析 `&&key` 时只识别这三类字符），并以模组名作为前缀，例如 `mymod_ok`。
- **模组存档数据**：为数据类标注 `[CLSaveData("mymod/main", Version = 1)]`，其字段会与原版存档一同保存和加载（使用游戏自带的 Newtonsoft.Json）；`CLAPI.Save.Get<T>()` 可获取当前存档对应的实例。数据写入 `.aicsave` 中原版数据之后，因此不影响原版读取；当模组数据无法读取时，会重置为初始值并给出提示，存档本身不受影响。
- **模组资源**：包中的 `Res/` 即资源文件夹。为类标注 `[CLResourceFolder]`、为静态字段标注 `[CLResource]`，启动时即自动填充；也可以用 `CLAPI.Res.For(modId)` 挂载该文件夹，获取图片、音频、视频和 PXLS。通过 `[CLResource]` 字段或 `Own` 入口请求的资源缺失时，会记录错误并改用占位对象（开启 "Strict resource mode"（严格资源模式）设置后则直接抛出异常）；直接调用 `Texture`、`Image`、`Audio` 等获取方法时，资源缺失会抛出 `ResourceNotFoundException`。参见 [模组包](doc/Cmod/README.md)。
- **扩展原版枚举**：`CLAPI.Enums.For<TEnum>()` 为模组内容分配不冲突的枚举值，并让原版的名称解析能够识别它们。
- **绘制**：`DrawingAPI.CreateSurface(...)` 创建绘制表面，可在屏幕或地图上绘制路径（填充/描边；矩形等形状都以路径表示）、图片和文字。
- **内容注册辅助工具**（供加载器内部使用，模组不能直接调用）：注册器类扫描，以及各模块共用的按 key 登记。参见 [内容](doc/Content/README.md)。
- **路径与类型扫描**：`CLAPI.Paths` 提供 CradleLoader 的文件夹约定，`CLAPI.Types` 扫描插件中的类型。

### 安装

1. 从 [cradleofstella.com](https://cradleofstella.com/zh/) 下载 CradleLoader 的 ZIP 压缩包。它面向单一游戏版本构建（0.30i，文件名中为 `aic030`），并包含 BepInEx 6。
2. 关闭游戏，将整个 ZIP 解压到游戏目录中（即包含 `AliceInCradle.exe` 的文件夹），覆盖已有文件。这会生成 `BepInEx\plugins\CradleLoader\`（加载器）和 `BepInEx\patchers\CradleLoader\`（预加载器，在启动时准备模组包）。
3. 模组以 `.cmod` 模组包的形式放入游戏目录中的 `Mods\`（启动时自动创建），并通过标题画面上的 **CradleLoader** 按钮管理。

游戏版本不匹配时，CradleLoader 不会启动，并会在游戏画面上显示提示。

启动时，CradleLoader 会从 cradleofstella.com 读取最新版本号；若有新版本发布，会在标题画面上显示提示。程序不会自动下载或安装任何内容；**Check for updates**（检查更新）设置可关闭该检查。

### 构建

在仓库根目录创建 `aic_path.txt`，内容只有一行：游戏根目录，即包含 `AliceInCradle_Data` 的文件夹。
构建时的游戏程序集引用以及 `deploy.ps1` 的部署目标都会读取该文件；游戏版本由此文件夹检测，并决定构建哪个版本。

```powershell
.\deploy.ps1                                          # 构建并部署到 aic_path.txt 中的游戏
.\deploy.ps1 -Package                                 # 以 Release 构建并打包到 dist\
.\deploy.ps1 -AicPath 'D:\another game copy'          # 本次运行部署到另一份游戏副本
dotnet build CradleLoader.slnx -p:AicGameDir='D:\another game copy'   # 仅构建
```

### 仓库结构

- `CradleLoader/`：源码，每个功能一个文件夹。
- `CradleLoader.Preloader/`：预加载器（BepInEx 补丁程序），在 BepInEx 扫描插件之前于启动时准备模组包；`Shared/` 下的源文件同时也会编译进加载器。
- `tools/`：开发工具。
- `doc/`：文档。`doc/GameAPI/GameAPI-Spec.csv` 是游戏 API 的逐成员约定；`doc/research/` 存放针对 0.29 版本的逆向工程笔记。

### 相关项目

- [CradleToolkit](https://github.com/AAAA9731/CradleToolkit)：用于 Visual Studio 和 VS Code 的扩展，提供项目模板、编辑器，以及 `.cui`、`.clang`、`.cmap` 等模组文件的代码生成。仅用于开发，运行时不需要。可从编辑器的扩展市场安装。
- [CradleNoels](https://github.com/AAAA9731/CradleNoels)：基于 CradleLoader 构建的多人联机模组。
- [文档](https://doc.cradleofstella.com/zh/)：制作模组的指南与 API 参考。

### 许可证

[LGPL-2.1](doc/LICENSE.txt)。
