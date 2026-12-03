# 模组包（.cmod）

模组包是一个 zip 文件（扩展名改为 `.cmod`），把一个模组的清单、代码、数据和素材打在一起。CradleLoader 按清单加载它。

## 放在哪里，怎么启停

把包放进游戏目录的 `Mods\` 下，和 `AliceInCradle.exe` 同一层。CradleLoader 启动时会自动建这个目录。

- 一个模组是一个 `.cmod` 文件，或结构相同的文件夹（开发时用）。
- 名字末尾加 `.disabled` 表示禁用：`Hat.cmod.disabled`，文件夹 `Hat.disabled`。
- 也可以在标题画面的模组管理页里切换。
- 启用、禁用都要重启游戏才生效。

## 包结构

```
Hat.cmod
├─ About/About.xml     必需
├─ About/Preview.png   可选，暂未使用
├─ Assemblies/         代码 dll，可选
├─ Data/               数据文件，可选；各内容模块逐步接入，目前内容仍按原方式登记
├─ Res/                素材，可选
└─ 0.29j/  0.30i/      可选的游戏版本目录
```

游戏版本目录按完整版本号命名（目前支持 `0.29j` 和 `0.30i`），里面同样放 `Assemblies/`、`Data/`、`Res/`。当前游戏版本那个目录里的文件覆盖根目录同路径的文件；其他版本的目录被忽略。

## About/About.xml

```xml
<Mod Id="someone.hatmod" Version="1.2.0">
  <Name>帽子</Name>
  <Author>某某</Author>
  <Description>给诺艾儿戴一顶帽子。</Description>
  <Url>https://example.com/hatmod</Url>
  <GameVersions>0.29j 0.30i</GameVersions>
  <Dependencies>
    <Mod Id="other.lib" MinVersion="1.0.0" />
  </Dependencies>
</Mod>
```

| 项 | 必填 | 说明 |
| --- | --- | --- |
| `Mod` 的 `Id` | 是 | 字母、数字、`.`、`_`、`-`。建议 `作者.模组名`，全小写。`CradleLoader` 和 `aic` 保留，不能用。所有包之间不能重复（不区分大小写），也不能和已安装的 BepInEx 插件 GUID 重复。同时是这个包的 BepInEx 插件 GUID。 |
| `Mod` 的 `Version` | 是 | 语义化版本 `主.次.修订`，如 `1.2.0`，可带预发布后缀，如 `1.2.0-beta`。 |
| `Name` | 否 | 显示名。没写就显示 Id。 |
| `Author` | 否 | 作者。显示在模组管理页。 |
| `Description` | 否 | 简介。显示在模组管理页。 |
| `Url` | 否 | 主页或发布页。显示在模组管理页。 |
| `GameVersions` | 否 | 支持的游戏版本，写完整版本号（如 `0.30i`，字母不能省），空格或逗号分隔。不写表示不限。当前游戏版本不在列表里时不加载。 |
| `Dependencies` 里的 `Mod` | 否 | 每项一个依赖。`Id` 可以是另一个包，也可以是普通 BepInEx 插件的 GUID。`MinVersion` 可选，表示最低版本。对 CradleLoader 的依赖自动加上，不用写。 |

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

- `CLMod.Package` 返回这个包的 `ModPackage`（`Id`、`Version`、`RootDirectory`、`ResDirectory`、`DataDirectory` 等），`Awake` 里就能用。
- `protected virtual void OnDataLoaded()`：CradleLoader 各模块初始化完、所有模组的内容都登记好之后调用一次。
- 原理：加载时 CradleLoader 为每个包生成一个 BepInEx 插件 dll。插件类继承入口类，并带上 About.xml 的信息。没有入口类或包里没有代码的，生成空插件，包照样算"已加载"。
- `CLAPI.Modules.Packages` 列出本次启动扫描到的全部包，包括禁用的和没加载成功的，带状态和原因。
- `CLAPI.Modules.PluginAssemblies` 包含已加载包 `Assemblies/` 里的全部程序集。现有的内容登记方式（各模块的注册类、嵌入资源等）在包里照样生效。
- 包可以引用别的包里的 dll，写成依赖即可。运行时 CradleLoader 从各包的 `Assemblies/` 里解析。

## 素材（Res/）

包里的 `Res/` 是素材目录，路径相对 `Res/` 写。

- 标了 `[CLResourceFolder("pics")]` 的静态类会自动绑定，`pics` 指 `Res/pics`。
- 需要手动取用时，用 `ResAPI.For(...)` 取得 `ModResources`，在模组自己的代码里直接调用 `MountDefault()`，挂载的就是包的 `Res/`。这个调用不能包一层转发，否则拿到的不是模组自己的目录。

普通 BepInEx 插件（不在包里的）仍是：dll 所在目录下，与 dll 同名的文件夹。

## 加载顺序

- BepInEx 先加载 `plugins` 目录里的普通插件。全部完成后，CradleLoader 再加载 `Mods` 里的包。
- 包之间按依赖排序。
- 包可以依赖普通插件；普通插件不能依赖包。

## 缓存

包会解到 `BepInEx\CradleLoader\cmod\<Id>\`，已叠好当前游戏版本的目录。包没变时，下次启动直接复用。删掉 `cmod` 目录也没关系，下次启动会重新解出。

文件夹形式的包也会复制到这里。所以游戏运行时可以照常重新编译开发目录里的 dll，重启游戏后生效。

## 打包与开发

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

没加载的包在模组管理页标"未加载"。悬停可以看到原因，例如：清单写错、Id 重复、不支持当前游戏版本、缺依赖或依赖版本不够、解包或生成插件出错。

详细日志在 `BepInEx\LogOutput.log`。
