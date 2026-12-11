# Mod packages (.cmod)

A mod package is a zip file (with the extension changed to `.cmod`) that bundles a mod's manifest, code, data and resources. CradleLoader installs it according to the manifest and hands it to BepInEx to load.

## Where to put them, and enabling/disabling

Put the package under `Mods\` in the game folder, next to `AliceInCradle.exe`. CradleLoader creates this folder automatically at startup.

- A mod is one `.cmod` file, or a folder with the same structure (for development).
- Adding `.disabled` to the end of the name disables it: `Hat.cmod.disabled`, folder `Hat.disabled`.
- It can also be toggled in the mod manager page on the title screen.
- Enabling and disabling both take effect after restarting the game.

### Installing from a zip in game

**Install from zip…** at the top of the mod manager page opens the system file picker (Windows only); pick a `.zip` or `.cmod`:

- Recognized: folders in the zip containing `About/About.xml` (such as `Mods/<Id>/`), a zip whose root is the package itself, and `.cmod` files in the zip. Only packages whose `GameVersion` is the current game version (or not set) are installed.
- Before installing, it lists whether each package is a new install, an update, a reinstall or a downgrade; packages with code, packages missing dependencies, and packages whose Id equals a BepInEx plugin GUID are flagged.
- Each package is written as `Mods\<Id>.cmod`, enabled. Old packages with the same Id in `Mods\` (enabled, disabled or folder form) are deleted.
- Install packages of CradleLoader and BepInEx themselves, and BepInEx plugins, cannot be installed in game; the reason is shown.
- Installed packages take effect after restarting the game.

**Open Mods folder** opens `Mods\` in Explorer.

### BepInEx plugins

The bottom of the mod manager page lists ordinary BepInEx plugins in `BepInEx\plugins\` (CradleLoader itself and plugins generated for mod packages are not listed), one row per dll:

- They can only be enabled and disabled, not installed or deleted. When a dll contains several plugins, they are toggled together.
- Disabling renames `X.dll` to `X.dll.disabled`, since BepInEx only loads `.dll`. Plugins are already loaded while the game runs, so after clicking "OK" the change is recorded in `BepInEx\CradleLoader\plugin-toggles.xml`, and the preloader renames the files on the next launch before BepInEx loads plugins. Without CradleLoader you can rename them back yourself.
- Hovering shows the GUID, file location, whether it is loaded, and which plugins and mods depend on it; disabling a plugin others depend on shows a warning.

## Package layout

```
Hat.cmod
|- About/About.xml     required
|- About/Preview.png   optional, not used yet
|- Assemblies/         code dlls, optional; only this level is read, subfolders are ignored
|- Data/<module>/      data for a content module, optional; files placed directly under Data/ are ignored
`- Res/                resources, optional
```

`Data/` has one folder per module, e.g. `Data/AI/`, `Data/Map/`. Content modules are being moved over gradually; currently only resources (`Res/`) are read from the installed folder, and other modules still register content the old way. `Data/Res/` is not allowed; resources go in `Res/`.

A package targets one game version. To support both 0.29j and 0.30i, make two packages, each with the matching version in `GameVersion`; players install the package for the game version they have.

## About/About.xml

With CradleToolkit's project template, this manifest is called `Main.cminfo` in the project (in the root folder) and is written as is to `About/About.xml` in the package when packing.

```xml
<Mod Id="someone.hatmod" Version="1.2.0">
  <Name>Hat</Name>
  <Author>Someone</Author>
  <Description>Puts a hat on Noel.</Description>
  <Url>https://example.com/hatmod</Url>
  <GameVersion>0.30i</GameVersion>
  <Dependencies>
    <Mod Id="other.lib" MinVersion="1.0.0" />
  </Dependencies>
</Mod>
```

| Item | Required | Description |
| --- | --- | --- |
| `Id` of `Mod` | Yes | Letters, digits, `.`, `_`, `-`; cannot end with `.`. `author.modname` in all lowercase is recommended. `CradleLoader` and `aic` are reserved. Cannot duplicate the GUID of an installed BepInEx plugin. It is also the BepInEx plugin GUID of this package and the name of its folders after installation. When `Mods\` has several packages with the same Id (case-insensitive, disabled ones included), only the one with the highest `Version` is used, the rest are treated as absent, and a warning is logged. |
| `Version` of `Mod` | Yes | Semantic version `major.minor.patch`, e.g. `1.2.0`, optionally with a pre-release suffix, e.g. `1.2.0-beta`. |
| `Name` | No | Display name. The Id is shown when not set. |
| `Author` | No | Author. Shown in the mod manager page. |
| `Description` | No | Summary. Shown in the mod manager page. |
| `Url` | No | Home page or release page. Shown in the mod manager page. |
| `GameVersion` | No | Which game version this package is made for, a full version number (e.g. `0.30i`; the letter cannot be omitted). Not set means any. Packages not for the current game version are treated as absent: not loaded, no error, not shown in the mod manager page. |
| `Mod` in `Dependencies` | No | One dependency per entry. `Id` can be another package or the GUID of a BepInEx plugin. Add `<Mod Id="CradleLoader" MinVersion="1.1.0" />` when the mod requires APIs from that loader version. The default loader dependency is added automatically when omitted. Packages cannot depend on each other in a cycle (A depends on B and B depends on A, or a longer loop); packages in the cycle are not loaded. |

Unknown elements and attributes are ignored.

## Code entry point

Do not put `[BepInPlugin]` on dlls in `Assemblies/`. If you do, the whole package is not loaded. The plugin's GUID, name, version and dependencies all come from About.xml.

For a code entry point, write a class that inherits `CradleLoader.Loader.CLMod`. At most one per package, and it must:

- Be public, not sealed or abstract.
- Have a public or protected parameterless constructor.

`CLMod` inherits `BaseUnityPlugin`, so `Awake`, `Update`, `Logger` and `Config` work as usual. The config file is `BepInEx/config/<Id>.cfg`. Apply Harmony patches in `Awake` as usual.

```csharp
using CradleLoader.Loader;
using HarmonyLib;

public class HatMod : CLMod
{
    void Awake()
    {
        new Harmony(Info.Metadata.GUID).PatchAll();
        Logger.LogInfo($"Resource folder: {Package.ResDirectory}");
    }

    protected override void OnDataLoaded()
    {
        // Content of all mods has been registered.
    }
}
```

- `CLMod.Package` returns this package's `ModPackage` (`Id`, `Version`, `PluginDirectory`, `ResDirectory`, `DataDirectoryOf(module)`, etc.), usable already in `Awake`.
- `protected virtual void OnDataLoaded()`: called once after CradleLoader's modules have initialized and the content of all mods has been registered.
- How it works: the preloader generates a BepInEx plugin dll for each package. The plugin class inherits the entry class and carries the information from About.xml. Packages with no entry class or no code get an empty plugin and still count as "loaded". The entry class is found by reading the dll's metadata, so dlls in the package are not loaded into the game early.
- `CLAPI.Modules.Packages` lists all packages scanned during this launch, including disabled ones and ones that failed to load, with status and reason.
- `CLAPI.Modules.PluginAssemblies` contains all assemblies in `Assemblies/` of loaded packages. Existing ways of registering content (each module's registrar classes, embedded resources, etc.) work as usual in packages. For packages that failed to load, their dlls are not loaded and not scanned.
- A package can reference dlls in another package; just declare it as a dependency. When several packages carry a dll with the same name (e.g. the same third-party library), only one copy is installed: the copy from the package installed first (dependencies are installed first) is used, the other packages use it, and a warning is logged; a dll with the same name that the game, BepInEx or other plugins already have is not installed either. The dll containing the entry class cannot share its name with another, otherwise the package fails to load.

## Resources (Res/)

`Res/` in the package is the resource folder; paths are written relative to `Res/`. After installation it is at `BepInEx\CradleLoader\content\Res\<Id>\`, and `Package.ResDirectory` is this folder.

- Static classes marked `[CLResourceFolder("pics")]` are bound automatically, with `pics` meaning `Res/pics`. In CradleToolkit, putting a `.cres` resource list in `Res\pics\` generates such a class on save.
- To access resources by hand, get a `ModResources` with `CLAPI.Res.For(...)` and call `MountDefault()` directly in the mod's own code; what gets mounted is the package's resource folder. This call cannot be wrapped in a forwarding helper, otherwise it does not get the mod's own folder.

Ordinary BepInEx plugins (not in a package) still use the folder next to the dll with the same name as the dll.

## Load flow

CradleLoader has two parts: the BepInEx plugin `plugins\CradleLoader\CradleLoader.dll`, and the preloader `patchers\CradleLoader\CradleLoader.Preloader.dll`. On every launch:

1. **The preloader** (before BepInEx scans plugins) first applies the BepInEx plugin toggles requested in the mod manager page (renaming), scans the plugins in `BepInEx\plugins\`, then sorts out `Mods\`:
   - Reads each package's About.xml. Packages with an invalid manifest and disabled packages are not installed; packages not for the current game version and older versions among packages with the same Id are treated as absent.
   - Packages whose dependencies form a cycle are all marked "cannot be loaded" and not installed.
   - Computes each package's MD5 (for a `.cmod`, the file itself; for a folder package, "relative path + content" as a whole) and compares it with the one recorded last time. If unchanged and last time's outputs are all still there, nothing is done. New or changed packages go through the full flow:
     - dlls in the package's `Assemblies/` and the generated plugin dll (`cmod.<Id>.dll`) go into `BepInEx\plugins\CradleLoader.Mods\<Id>\`;
     - `Res/` goes into `BepInEx\CradleLoader\content\Res\<Id>\`;
     - `Data/<module>/` goes into `BepInEx\CradleLoader\content\<module>\<Id>\`.
   - For packages installed last time but not this time (deleted, disabled, switched to another game version, failed this time), these folders are deleted.
   - The result is written to `BepInEx\CradleLoader\mods-state.xml`.
2. **BepInEx** loads the generated plugins like ordinary plugins: sorted by dependencies, and those with missing dependencies or insufficient dependency versions are not loaded. Generated plugins all depend on CradleLoader, so CradleLoader always loads first; it reads the state file in its `Awake`, so `Package` is available in the mod's own `Awake`.
3. After everything has loaded, CradleLoader compares "what was installed" with "what BepInEx actually loaded" and marks the ones that did not load with a reason.

Therefore:

- Packages can depend on ordinary plugins, and ordinary plugins can depend on packages (using the package Id).
- Enabling, disabling, changing versions and deleting are all handled by the preloader on the next launch, with no manual cleanup.
- When the game version and CradleLoader do not match, the preloader installs no packages and removes those installed last time.

## Installed files

| Location | Content |
| --- | --- |
| `BepInEx\plugins\CradleLoader.Mods\<Id>\` | dlls from the package and the generated plugin dll |
| `BepInEx\CradleLoader\content\Res\<Id>\` | `Res/` from the package |
| `BepInEx\CradleLoader\content\<module>\<Id>\` | `Data/<module>/` from the package, read by that module itself |
| `BepInEx\CradleLoader\mods-state.xml` | This launch's status, reason, MD5 and output list for each package, plus the BepInEx plugin list |
| `BepInEx\CradleLoader\plugin-toggles.xml` | Plugin toggles requested in the mod manager page; deleted after being applied on the next launch |
| `BepInEx\CradleLoader\install-tmp\` | Temporary files when installing from a zip; deleted when done or canceled |

All of these are managed by the preloader: anything under `CradleLoader.Mods` and `content` that does not belong to an installed mod is deleted, so do not put other files there. Deleting them entirely is fine; the next launch installs them again. If some files of a package are deleted by hand, the next launch reinstalls that package.

Folder packages are copied over the same way. During development, after changing dlls or resources in the folder, restarting the game applies them (the content changed, so the MD5 changed).

## Packing and development

With the **CradleLoader Mod** project template of [CradleToolkit](https://github.com/AAAA9731/CradleToolkit) (a Visual Studio extension), all of the following is already set up: the manifest is in `Main.cminfo` in the project root (same content as the About.xml below, written to `About/About.xml` in the package when packing) and edited in its editor page; every build packs a `.cmod` automatically, optionally copying it into the game's `Mods\`; right-click the project to export a `.cmod`. When setting up a project yourself, follow the steps below.

Packing requirements:

- File names in the zip must be UTF-8 encoded. Windows Explorer's built-in "Compress" may use the system code page for non-ASCII (e.g. Chinese) file names, which is rejected. Use 7-Zip or the MSBuild task below.
- The package cannot contain absolute paths or `..`.

During development you can put the package folder directly under `Mods\`, or use a directory junction pointing to the development folder:

```bat
mklink /J "<game folder>\Mods\HatMod" "D:\dev\HatMod\pkg"
```

For release, pack it as a `.cmod`. The MSBuild task below copies the dll into `pkg\Assemblies` after the build and then packs a `.cmod`. `pkg\` is the package folder, containing `About\About.xml` and so on.

```xml
<Target Name="PackCmod" AfterTargets="Build">
  <PropertyGroup>
    <CmodDir>$(MSBuildProjectDirectory)\pkg\</CmodDir>
  </PropertyGroup>
  <Copy SourceFiles="$(TargetPath)" DestinationFolder="$(CmodDir)Assemblies" />
  <ZipDirectory SourceDirectory="$(CmodDir)" DestinationFile="$(OutDir)$(AssemblyName).cmod" Overwrite="true" />
</Target>
```

## When something goes wrong

When a package fails to load, every launch shows "These Mods Failed to Load" on the title screen, one mod per line with a reason:

| Reason | Description |
| --- | --- |
| About.xml is invalid | About.xml is missing or malformed |
| cannot be loaded (circular dependency) | Depends on other packages in a cycle |
| error while unpacking it or generating its plugin | Corrupt package, file names not UTF-8, its own `[BepInPlugin]`, an invalid entry class, `Data/Res/`, etc. |
| missing dependency xx | A package or plugin it depends on is not installed |
| the installed version of xx is not the one required | The installed version is below `MinVersion` |
| dependency xx was not loaded | A package it depends on failed to load itself |
| its Id is already used by the plugin xx | An ordinary plugin uses the same GUID with a higher version |

Once confirmed, it does not show again this launch. In the mod manager page these packages are marked "not loaded"; hover to see the original English message.

Detailed logs are in `BepInEx\LogOutput.log`; preloader entries start with `CradleLoader Preloader`.
