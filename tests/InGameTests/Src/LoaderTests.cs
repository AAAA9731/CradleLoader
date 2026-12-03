using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using BepInEx.Unity.Mono.Bootstrap;
using CradleLoader;
using CradleLoader.Infra;
using CradleLoader.Loader;
using CradleLoader.Res;
using UnityEngine;

namespace CLTest
{
    /// <summary>.cmod 加载器：本包自己的加载结果，以及 Fixtures 里各种有问题的包被判成什么状态。</summary>
    internal static class LoaderTests
    {
        internal const string MainId = "cltest.main";

        static ModPackage Main => Check.NotNull(TestMod.Instance.Package, "TestMod.Package");

        static ModPackage BySource(string fileName)
            => CLAPI.Modules.Packages.FirstOrDefault(p => string.Equals(Path.GetFileName(p.SourcePath), fileName, StringComparison.OrdinalIgnoreCase));

        [Test(Stage.Startup, "包信息来自 About.xml", Order = 0)]
        static void Manifest()
        {
            ModPackage package = Main;
            Check.Equal(MainId, package.Id, "Id");
            Check.Equal("CradleLoader 自动测试", package.Name, "Name");
            Check.Equal("1.0.0", package.Version, "Version");
            Check.Equal("CradleLoader", package.Author, "Author");
            Check.Equal(ModPackageState.Loaded, package.State, "State");
            Check.True(package.Problem == null, "Problem should be null, got: " + package.Problem);
            Check.True(!package.IsFolder, "the main package should be a zip");
            Check.Equal("CLTest.Main.cmod", Path.GetFileName(package.SourcePath), "source file name");
            Check.True(package.Enabled, "Enabled");
            Check.Equal(2, package.GameVersions.Count, "GameVersions count");
            Check.True(package.GameVersions.Contains(Application.version), "GameVersions contains the running version");
        }

        [Test(Stage.Startup, "BepInEx 插件信息与生成的插件类", Order = 1)]
        static void GeneratedPlugin()
        {
            ModPackage package = Main;
            PluginInfo info = Check.NotNull(package.Plugin, "Package.Plugin");
            Check.Equal(MainId, info.Metadata.GUID, "GUID");
            Check.Equal("CradleLoader 自动测试", info.Metadata.Name, "plugin name");
            Check.Equal("1.0.0", info.Metadata.Version.ToString(), "plugin version");
            Check.True(UnityChainloader.Instance.Plugins.ContainsKey(MainId), "registered in Chainloader.Plugins");
            Check.True(info.Dependencies.Any(d => d.DependencyGUID == "CradleLoader"), "depends on CradleLoader");

            Type type = TestMod.Instance.GetType();
            Check.Equal("CradleLoader.Packages.Plugin_cltest_main", type.FullName, "generated type");
            Check.True(type.IsSealed, "generated type is sealed");
            Check.Equal(typeof(TestMod), type.BaseType, "generated type derives from the entry class");
            Check.Equal("cmod." + MainId, type.Assembly.GetName().Name, "generated assembly name");
            Check.True(ReferenceEquals(info.Instance, TestMod.Instance), "PluginInfo.Instance is this mod");
        }

        [Test(Stage.Startup, "生命周期：Awake 与 OnDataLoaded", Order = 2)]
        static void Lifecycle()
        {
            Check.Equal(1, TestMod.AwakeCount, "Awake count");
            Check.Equal(1, TestMod.DataLoadedCount, "OnDataLoaded count");
            Check.True(TestMod.AwakeFrame <= TestMod.DataLoadedFrame, $"Awake (frame {TestMod.AwakeFrame}) before OnDataLoaded (frame {TestMod.DataLoadedFrame})");
            Check.True(ReferenceEquals(TestMod.PackageInAwake, Main), "Package is already available in Awake");
        }

        [Test(Stage.Startup, "包里的程序集与缓存目录", Order = 3)]
        static void Assemblies()
        {
            ModPackage package = Main;
            var assembly = typeof(TestMod).Assembly;
            Check.True(package.Assemblies.Contains(assembly), "Package.Assemblies contains the entry assembly");
            string root = Check.NotNull(package.RootDirectory, "RootDirectory");
            string cache = Path.GetFullPath(CLAPI.Paths.PackageCacheDir);
            Check.True(Path.GetFullPath(root).StartsWith(cache, StringComparison.OrdinalIgnoreCase), $"cache root {root} is under {cache}");
            Check.True(Path.GetFullPath(assembly.Location).StartsWith(Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase), $"assembly loaded from the cache ({assembly.Location})");
            Check.True(CLAPI.Modules.PluginAssemblies.Contains(assembly), "Modules.PluginAssemblies contains the package assembly");
            Check.True(CLAPI.Modules.IsLoaded(MainId), "Modules.IsLoaded(cltest.main)");
            Check.True(CLAPI.Modules.Packages.Contains(package), "Modules.Packages contains the package");

            string stamp = Path.Combine(root, ".cmod-stamp");
            Check.True(File.Exists(stamp), "cache stamp exists");
            Check.Contains(File.ReadAllText(stamp), "|" + Application.version + "|", "cache stamp records the game version");
        }

        [Test(Stage.Startup, "Res/Data 目录与游戏版本目录叠加", Order = 4)]
        static void Overlay()
        {
            ModPackage package = Main;
            string res = Check.NotNull(package.ResDirectory, "ResDirectory");
            Check.Equal("root", File.ReadAllText(Path.Combine(res, "probe.txt")).Trim(), "Res/probe.txt");
            Check.Equal(Application.version, File.ReadAllText(Path.Combine(res, "version.txt")).Trim(), "Res/version.txt comes from the running version's directory");
            Check.True(File.Exists(Path.Combine(package.DataDirectory, "sample.txt")), "Data/sample.txt exists");
            foreach (string version in new[] { "0.29j", "0.30i" })
            {
                Check.True(!Directory.Exists(Path.Combine(package.RootDirectory, version)), $"version directory {version}/ is not copied into the cache");
            }

            Check.Equal(Path.GetFullPath(res), Path.GetFullPath(CLAPI.Paths.DefaultResRootOf(typeof(TestMod).Assembly)), "Paths.DefaultResRootOf(package assembly)");
        }

        [Test(Stage.Startup, "ResAPI：MountDefault 挂到包的 Res/", Order = 5)]
        static void ResMount()
        {
            ModResources resources = ResAPI.For(MainId).MountDefault();
            using IResourceLease<byte[]> lease = resources.Bytes("probe.txt");
            Check.Equal("root", Encoding.UTF8.GetString(lease.Value).Trim(), "Bytes(probe.txt)");
        }

        /// <summary>Fixtures 目录里每个包应被判成的状态，以及 Problem 里应出现的关键字。</summary>
        static readonly (string Source, ModPackageState State, string Problem)[] Expectations =
        {
            ("CLTest.DataOnly", ModPackageState.Loaded, null),
            ("CLTest.Disabled.disabled", ModPackageState.Disabled, null),
            ("CLTest.BadVersion", ModPackageState.Invalid, "is not a valid semantic version"),
            ("CLTest.Reserved", ModPackageState.Invalid, "is reserved"),
            ("CLTest.NoAbout", ModPackageState.Invalid, "About/About.xml not found"),
            ("CLTest.ShortGameVersion", ModPackageState.Invalid, "is not a full game version"),
            ("CLTest.OldGame", ModPackageState.Unsupported, "Supports game version(s) 0.28a"),
            ("CLTest.MissingDep", ModPackageState.NotLoaded, "Missing dependency 'cltest.nonexistent'"),
            ("CLTest.TooLow", ModPackageState.NotLoaded, "Requires 'cltest.main' >=9.0.0"),
            ("CLTest.Chained", ModPackageState.NotLoaded, "Dependency 'cltest.missingdep' was not loaded"),
            ("CLTest.DupA", ModPackageState.Invalid, "Duplicate Id 'cltest.dup'"),
            ("CLTest.DupB", ModPackageState.Invalid, "Duplicate Id 'cltest.dup'"),
        };

        [Test(Stage.Startup, "Fixtures：各种问题包的状态与原因", Order = 6)]
        static void Fixtures()
        {
            var problems = new List<string>();
            foreach (var (source, state, problem) in Expectations)
            {
                ModPackage package = BySource(source);
                if (package == null)
                {
                    problems.Add($"{source}: not found in Mods/ (deploy the fixtures)");
                    continue;
                }

                if (package.State != state)
                {
                    problems.Add($"{source}: state {package.State}, expected {state} (problem: {package.Problem})");
                    continue;
                }

                if (problem != null && (package.Problem == null || package.Problem.IndexOf(problem, StringComparison.Ordinal) < 0))
                {
                    problems.Add($"{source}: problem <{package.Problem}> does not contain <{problem}>");
                }

                bool shouldHavePlugin = state == ModPackageState.Loaded;
                if (shouldHavePlugin != (package.Plugin != null))
                {
                    problems.Add($"{source}: Plugin is {(package.Plugin == null ? "null" : "set")}");
                }

                bool hasProblem = CLManagementUI.HasProblem(package);
                bool expectProblem = state is ModPackageState.Invalid or ModPackageState.Unsupported or ModPackageState.Failed or ModPackageState.NotLoaded;
                if (hasProblem != expectProblem)
                {
                    problems.Add($"{source}: manager HasProblem = {hasProblem}, expected {expectProblem}");
                }
            }

            Check.True(problems.Count == 0, string.Join("; ", problems));
        }

        [Test(Stage.Startup, "纯数据包：没有代码也生成插件", Order = 7)]
        static void DataOnly()
        {
            ModPackage package = Check.NotNull(BySource("CLTest.DataOnly"), "CLTest.DataOnly");
            Check.True(package.IsFolder, "folder package");
            Check.True(CLAPI.Modules.IsLoaded("cltest.dataonly"), "Modules.IsLoaded(cltest.dataonly)");
            PluginInfo info = Check.NotNull(package.Plugin, "Plugin");
            Check.NotNull(info.Instance, "Plugin.Instance");
            Check.Equal(typeof(CLMod), info.Instance.GetType().BaseType, "base type of the generated plugin");
            Check.Equal(0, package.Assemblies.Count, "Assemblies count");
            Check.True(File.Exists(Path.Combine(package.DataDirectory, "hello.txt")), "Data/hello.txt copied into the cache");
            Check.True(ReferenceEquals(((CLMod)info.Instance).Package, package), "CLMod.Package of the data-only plugin");
        }

        [Test(Stage.Startup, "游戏版本限定为 0.29j / 0.30i", Order = 8)]
        static void GameVersion()
        {
            string running = Application.version;
            Check.True(running == "0.29j" || running == "0.30i", "running version is supported: " + running);
            Check.Equal(running, GameVersionGuard.BuiltFor, "CradleLoader was built for the running version");
            Check.Equal(running, GameVersionGuard.Current, "GameVersionGuard.Current");
            Check.True(!GameVersionGuard.Blocked, "not blocked");
        }
    }
}
