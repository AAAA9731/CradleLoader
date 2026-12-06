# 模组包（.cmod）

模组包是一个 zip 文件（扩展名改为 `.cmod`），把一个模组的清单、代码、数据和素材打在一起。CradleLoader 按清单把它装好，交给 BepInEx 加载。

## 放在哪里，怎么启停

把包放进游戏目录的 `Mods\` 下，和 `AliceInCradle.exe` 同一层。CradleLoader 启动时会自动建这个目录。

- 一个模组是一个 `.cmod` 文件，或结构相同的文件夹（开发时用）。
- 名字末尾加 `.disabled` 表示禁用：`Hat.cmod.disabled`，文件夹 `Hat.disabled`。
- 也可以在标题画面的模组管理页里切换。
- 启用、禁用都要重启游戏才生效。

### 在游戏里从 zip 安装

模组管理页上方的 **从 zip 安装…** 打开系统的选择文件窗口（只支持 Windows），选一个 `.zip` 或 `.cmod`：

- zip 里含 `About/About.xml` 的文件夹（比如 `Mods/<Id>/`）、根目录直接就是包的 zip、zip 里的 `.cmod` 都认。只装 `GameVersion` 是当前游戏版本（或没写）的包。
- 装之前列出每个包是新装、更新、重装还是降级；带代码的、缺依赖的、Id 和 BepInEx 插件 GUID 相同的都会提示。
- 每个包写成 `Mods\<Id>.cmod`，是启用状态。`Mods\` 里同 Id 的旧包（启用的、禁用的、文件夹形式的都算）直接删掉。
- CradleLoader 和 BepInEx 本体的安装包、BepInEx 插件在游戏里装不了，会说明原因。
- 装好的包要重启游戏才生效。

**打开 Mods 文件夹** 在资源管理器里打开 `Mods\`。

### BepInEx 插件

模组管理页下方列出 `BepInEx\plugins\` 里的普通 BepInEx 插件（CradleLoader 自己和模组包生成的不列），一个 dll 一行：

- 只能启用、禁用，不能安装、删除。一个 dll 里有几个插件时一起启停。
- 禁用就是把 `X.dll` 改名成 `X.dll.disabled`，BepInEx 只加载 `.dll`。游戏运行时插件已经加载，所以点"确定"后先记进 `BepInEx\CradleLoader\plugin-toggles.xml`，下次启动时由预加载器在 BepInEx 加载插件之前改名。不用 CradleLoader 时也可以自己改回来。
- 悬停能看到 GUID、文件位置、有没有加载，以及哪些插件和模组依赖它；禁用被依赖的插件时会提醒。

## 包结构

```
Hat.cmod
├─ About/About.xml     必需
├─ About/Preview.png   可选，暂未使用
├─ Assemblies/         代码 dll，可选；只认这一层，子文件夹会被忽略
├─ Data/<模块名>/      交给某个内容模块的数据，可选；直接放在 Data/ 下的文件会被忽略
└─ Res/                素材，可选
```

`Data/` 下按模块分文件夹，例如 `Data/AI/`、`Data/Map/`。各内容模块逐步接入，目前只有素材（`Res/`）从装好的目录读取，其余模块的内容仍按原方式登记。`Data/Res/` 不允许，素材放 `Res/`。

一个包只对应一个游戏版本。同一个模组要支持 0.29j 和 0.30i，就做两个包，各自在 `GameVersion` 里写上对应的版本；玩家装哪个版本的游戏就放哪个包。

## About/About.xml

用 CradleToolkit 的项目模板时，这份清单在项目里叫 `Main.cminfo`（根目录），打包时原样写成包里的 `About/About.xml`。

```xml
<Mod Id="someone.hatmod" Version="1.2.0">
  <Name>帽子</Name>
  <Author>某某</Author>
  <Description>给诺艾儿戴一顶帽子。</Description>
  <Url>https://example.com/hatmod</Url>
  <GameVersion>0.30i</GameVersion>
  <Dependencies>
    <Mod Id="other.lib" MinVersion="1.0.0" />
  </Dependencies>
</Mod>
```

| 项 | 必填 | 说明 |
| --- | --- | --- |
| `Mod` 的 `Id` | 是 | 字母、数字、`.`、`_`、`-`，不能以 `.` 结尾。建议 `作者.模组名`，全小写。`CradleLoader` 和 `aic` 保留，不能用。不能和已安装的 BepInEx 插件 GUID 重复。同时是这个包的 BepInEx 插件 GUID，以及装好后各目录的名字。`Mods\` 里有几个包 Id 相同（不区分大小写，禁用的也算）时只认 `Version` 最大的那个，其余的当作不存在，日志里记一条警告。 |
| `Mod` 的 `Version` | 是 | 语义化版本 `主.次.修订`，如 `1.2.0`，可带预发布后缀，如 `1.2.0-beta`。 |
| `Name` | 否 | 显示名。没写就显示 Id。 |
| `Author` | 否 | 作者。显示在模组管理页。 |
| `Description` | 否 | 简介。显示在模组管理页。 |
| `Url` | 否 | 主页或发布页。显示在模组管理页。 |
| `GameVersion` | 否 | 这个包是给哪个游戏版本做的，写一个完整版本号（如 `0.30i`，字母不能省）。不写表示不限。不是当前游戏版本的包直接当作不存在：不加载、不报错，也不出现在模组管理页。 |
| `Dependencies` 里的 `Mod` | 否 | 每项一个依赖。`Id` 可以是另一个包，也可以是普通 BepInEx 插件的 GUID。`MinVersion` 可选，表示最低版本。对 CradleLoader 的依赖自动加上，不用写。包之间不能循环依赖（A 依赖 B、B 又依赖 A，或者绕一圈回来），环上的包都不加载。 |

不认识的元素和属性会被忽略。

## 代码入口

`Assemblies/` 里的 dll 不要写 `[BepInPlugin]`。写了，整个包都不加载。插件的 GUID、名字、版本和依赖都来自 About.xml。

想要代码入口，写一个继承 `CradleLoader.Loader.CLMod` 的类。一个包最多一个，要求：

- public，不能是 sealed 或 abstract。
- 有 public 或 protected 的无参构造函数。

`CLMod` 继承 `BaseUnityPlugin`，所以 `Awake`、`Update`、`Logger`、`Config` 照常用。配置文件是 `BepInEx/config/<Id>.cfg`。Harmony 补丁照常在 `Awake` 里打。

```csharp
using CradleLoader.Loader;
using HarmonyLib;

public class HatMod : CLMod
{
    void Awake()
    {
        new Harmony(Info.Metadata.GUID).PatchAll();
        Logger.LogInfo($"素材目录：{Package.ResDirectory}");
    }

    protected override void OnDataLoaded()
    {
        // 所有模组的内容都已登记。
    }
}
```

- `CLMod.Package` 返回这个包的 `ModPackage`（`Id`、`Version`、`PluginDirectory`、`ResDirectory`、`DataDirectoryOf(模块名)` 等），`Awake` 里就能用。
- `protected virtual void OnDataLoaded()`：CradleLoader 各模块初始化完、所有模组的内容都登记好之后调用一次。
- 原理：预加载器为每个包生成一个 BepInEx 插件 dll。插件类继承入口类，并带上 About.xml 的信息。没有入口类或包里没有代码的，生成空插件，包照样算"已加载"。入口类是读 dll 的元数据找出来的，包里的 dll 不会提前加载进游戏。
- `CLAPI.Modules.Packages` 列出本次启动扫描到的全部包，包括禁用的和没加载成功的，带状态和原因。
- `CLAPI.Modules.PluginAssemblies` 包含已加载包 `Assemblies/` 里的全部程序集。现有的内容登记方式（各模块的注册类、嵌入资源等）在包里照样生效。没加载成功的包，它的 dll 不会被加载，也不参与扫描。
- 包可以引用别的包里的 dll，写成依赖即可。几个包带了同名的 dll（比如同一个第三方库）时只装一份：先装的包（被依赖的先装）那份生效，其余包用它的，日志里记一条警告；游戏、BepInEx 或其它插件已经有的同名 dll 也不再装。入口类所在的 dll 不能和别处重名，否则这个包加载失败。

## 素材（Res/）

包里的 `Res/` 是素材目录，路径相对 `Res/` 写。装好后在 `BepInEx\CradleLoader\content\Res\<Id>\`，`Package.ResDirectory` 就是这个目录。

- 标了 `[CLResourceFolder("pics")]` 的静态类会自动绑定，`pics` 指 `Res/pics`。CradleToolkit 里在 `Res\pics\` 放一个 `.cres` 资源清单，保存时就生成这样的类。
- 需要手动取用时，用 `CLAPI.Res.For(...)` 取得 `ModResources`，在模组自己的代码里直接调用 `MountDefault()`，挂载的就是包的素材目录。这个调用不能包一层转发，否则拿到的不是模组自己的目录。

普通 BepInEx 插件（不在包里的）仍是：dll 所在目录下，与 dll 同名的文件夹。

## 加载流程

CradleLoader 由两部分组成：BepInEx 插件 `plugins\CradleLoader\CradleLoader.dll`，和预加载器 `patchers\CradleLoader\CradleLoader.Preloader.dll`。每次启动：

1. **预加载器**（BepInEx 扫描插件之前）先执行模组管理页里提的 BepInEx 插件启停（改名），扫描 `BepInEx\plugins\` 里的插件，然后整理 `Mods\`：
   - 读各包的 About.xml。清单有误的包、禁用的包不装；不是当前游戏版本的包、同 Id 里版本较旧的包当作不存在。
   - 包之间的依赖成环的，环上的包都判为"无法加载"，不装。
   - 算每个包的 MD5（`.cmod` 是文件本身；文件夹包按"相对路径 + 内容"整体算），和上次记下的比。没变、上次的产物也都还在的，什么都不做。新的或变了的，走完整流程：
     - 包里 `Assemblies/` 的 dll 和生成的插件 dll（`cmod.<Id>.dll`）放进 `BepInEx\plugins\CradleLoader.Mods\<Id>\`；
     - `Res/` 放进 `BepInEx\CradleLoader\content\Res\<Id>\`；
     - `Data/<模块名>/` 放进 `BepInEx\CradleLoader\content\<模块名>\<Id>\`。
   - 上次装过、这次不装的包（删了、禁用了、换成别的游戏版本的、这次失败的），把它的这些目录删掉。
   - 结果写进 `BepInEx\CradleLoader\mods-state.xml`。
2. **BepInEx** 像加载普通插件一样加载生成的插件：按依赖排序，缺依赖、依赖版本不够的不加载。生成的插件都依赖 CradleLoader，所以 CradleLoader 总是先加载；它在 `Awake` 里读状态文件，模组自己的 `Awake` 里就能拿到 `Package`。
3. 全部加载完后，CradleLoader 对照"装了哪些"和"BepInEx 实际加载了哪些"，没加载上的标上原因。

因此：

- 包可以依赖普通插件，普通插件也可以依赖包（写包的 Id）。
- 启用、禁用、换版本、删除，都在下次启动时由预加载器处理，不用手动清理。
- 游戏版本和 CradleLoader 对不上时，预加载器不装任何包，并撤掉上次装的。

## 装好的文件

| 位置 | 内容 |
| --- | --- |
| `BepInEx\plugins\CradleLoader.Mods\<Id>\` | 包里的 dll 和生成的插件 dll |
| `BepInEx\CradleLoader\content\Res\<Id>\` | 包里的 `Res/` |
| `BepInEx\CradleLoader\content\<模块名>\<Id>\` | 包里的 `Data/<模块名>/`，由该模块自己读取 |
| `BepInEx\CradleLoader\mods-state.xml` | 本次每个包的状态、原因、MD5 和产物清单，以及 BepInEx 插件列表 |
| `BepInEx\CradleLoader\plugin-toggles.xml` | 模组管理页里提的插件启停，下次启动执行后删掉 |
| `BepInEx\CradleLoader\install-tmp\` | 从 zip 安装时的临时文件，装完或取消就删 |

这些都由预加载器管理：`CradleLoader.Mods` 和 `content` 下不属于已装模组的东西会被删掉，不要往里放别的文件。整个删掉也没关系，下次启动会重新装出来。手动删了某个包的部分文件，下次启动也会把这个包重装一遍。

文件夹形式的包同样复制过去。开发时改了文件夹里的 dll 或素材，重启游戏即生效（内容变了，MD5 也就变了）。

## 打包与开发

用 [CradleToolkit](https://github.com/AAAA9731/CradleToolkit)（Visual Studio 扩展）的 **CradleLoader Mod** 项目模板时，下面这些都已经配好：清单写在项目根目录的 `Main.cminfo` 里（内容和下面的 About.xml 一样，打包时写成包里的 `About/About.xml`），在它的编辑页里改，每次编译自动打成 `.cmod`，可选复制进游戏的 `Mods\`，右键项目导出 `.cmod`。自己搭项目时参照下面的做法。

打包要求：

- zip 里的文件名必须是 UTF-8 编码。Windows 资源管理器自带的"压缩"对中文文件名可能用系统代码页，会被拒绝。用 7-Zip，或下面的 MSBuild 任务。
- 包内不能有绝对路径，也不能有 `..`。

开发时，可以在 `Mods\` 下直接放包文件夹，也可以用目录联接指向开发目录：

```bat
mklink /J "游戏目录\Mods\HatMod" "D:\dev\HatMod\pkg"
```

发布时打成 `.cmod`。下面的 MSBuild 任务在编译后把 dll 拷进 `pkg\Assemblies`，再打成 `.cmod`。`pkg\` 是包的目录，里面有 `About\About.xml` 等。

```xml
<Target Name="PackCmod" AfterTargets="Build">
  <PropertyGroup>
    <CmodDir>$(MSBuildProjectDirectory)\pkg\</CmodDir>
  </PropertyGroup>
  <Copy SourceFiles="$(TargetPath)" DestinationFolder="$(CmodDir)Assemblies" />
  <ZipDirectory SourceDirectory="$(CmodDir)" DestinationFile="$(OutDir)$(AssemblyName).cmod" Overwrite="true" />
</Target>
```

## 出问题时

有包没加载成功时，每次启动都会在标题画面弹出"以下模组加载失败"，每行一个模组和一句原因：

| 原因 | 说明 |
| --- | --- |
| 清单有误 | About.xml 缺失或写错 |
| 无法加载（循环依赖） | 和别的包互相依赖 |
| 解包或生成出错 | 包损坏、文件名不是 UTF-8、自带 `[BepInPlugin]`、入口类不合规、`Data/Res/` 等 |
| 缺少依赖 xx | 依赖的包或插件没有安装 |
| 依赖 xx 的版本不符 | 装的版本低于 `MinVersion` |
| 依赖 xx 没有加载 | 依赖的包自己没加载成功 |
| Id 与已安装的插件 xx 重复 | 有个普通插件用了同样的 GUID，且版本更高 |

确认后本次不再弹。模组管理页里这些包标"未加载"，悬停可以看到英文原文。

详细日志在 `BepInEx\LogOutput.log`；预加载器的记录以 `CradleLoader Preloader` 开头。
