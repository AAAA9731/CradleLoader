<div align="center">

<img src="CradleLoader/cl_icon.png" width="128" alt="CradleLoader" />

# CradleLoader

**Mod loader for Alice in Cradle**

[![License: LGPL v2.1](https://img.shields.io/badge/license-LGPL%202.1-blue.svg)](doc/LICENSE.txt)
[![BepInEx](https://img.shields.io/badge/BepInEx-6.0-9b59b6.svg)](https://docs.bepinex.dev/)
[![Status](https://img.shields.io/badge/status-WIP-orange.svg)]()

<img src="https://access-counter.vercel.app/api/counter?name=AAAA9731" />

</div>

---

CradleLoader is a mod loader for Alice in Cradle: a single BepInEx 6 plugin, `CradleLoader.dll`.
One source tree builds separately for game 0.29j and 0.30i; only these exact versions are supported. Mods reference it to plug their content into the game's own UI and systems.

## Core features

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

## Installation

1. Install BepInEx 6 (Unity Mono) for the game.
2. Release packages are split by game version (`aic029` / `aic030` in the file name). Pick the one matching your game and extract it into `BepInEx\`, giving `BepInEx\plugins\CradleLoader\` (the loader) and `BepInEx\patchers\CradleLoader\` (the preloader, which prepares mod packages at startup).
3. Mods go as `.cmod` packages into `Mods\` in the game folder (next to `AliceInCradle.exe`, created automatically at startup).

When the game version does not match, CradleLoader does not start and shows a notice on the game screen.

## Building

Create `aic_path.txt` in the repository root with a single line: the game root folder, the one that contains `AliceInCradle_Data`.
Both the game assembly references at build time and the deploy target of `deploy.ps1` read it; the game version is detected from this folder and decides which version gets built.

```powershell
.\deploy.ps1                                          # build and deploy to the game in aic_path.txt
.\deploy.ps1 -Package                                 # build Release and package into dist\
.\deploy.ps1 -AicPath 'D:\another game copy'          # deploy to another game copy for this run
dotnet build CradleLoader.slnx -p:AicGameDir='D:\another game copy'   # build only
```

## Repository layout

- `CradleLoader/`: source, one folder per feature.
- `CradleLoader.Preloader/`: the preloader (BepInEx patcher), which prepares mod packages at startup before BepInEx scans plugins; the source files under `Shared/` are also compiled into the loader.
- `tools/`: development tools.
- `doc/`: documentation. `doc/GameAPI/GameAPI-Spec.csv` is the per-member contract of the Game API; `doc/research/` holds reverse-engineering notes on game 0.29.

## Related projects

[CradleToolkit](https://github.com/AAAA9731/CradleToolkit): a Visual Studio extension with editors and code generation for `.cui`, `.clang`, `.cmap` and other files; used during development, not needed at runtime.

## License

[LGPL-2.1](doc/LICENSE.txt).
