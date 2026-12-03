using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using BepInEx.Unity.Mono.Bootstrap;
using CradleLoader;
using CradleLoader.Infra;
using CradleLoader.Loader;
using CradleLoader.Loader.Packages;
using CradleLoader.Res;
using CradleLoader.Title;
using UnityEngine;

namespace CLTest
{
    /// <summary>.cmod 加载器（预加载器装包、BepInEx 加载）：本包自己的加载结果，以及 Fixtures 里各种有问题的包被判成什么状态。</summary>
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
            Check.True(package.GameVersion == null, "GameVersion is not declared, got: " + package.GameVersion);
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

        [Test(Stage.Startup, "包里的程序集与插件目录", Order = 3)]
        static void Assemblies()
        {
            ModPackage package = Main;
            var assembly = typeof(TestMod).Assembly;
            Check.True(package.Assemblies.Contains(assembly), "Package.Assemblies contains the entry assembly");
            string dir = Check.NotNull(package.PluginDirectory, "PluginDirectory");
            Check.Equal(Path.GetFullPath(Path.Combine(CLAPI.Paths.ModPluginsDir, MainId)), Path.GetFullPath(dir), "plugin directory is plugins/CradleLoader.Mods/<Id>");
            Check.True(IsUnder(assembly.Location, dir), $"package assembly loaded from the plugin directory ({assembly.Location})");
            Check.True(IsUnder(TestMod.Instance.GetType().Assembly.Location, dir), "generated plugin loaded from the plugin directory");
            Check.True(File.Exists(Path.Combine(dir, "cmod." + MainId + ".dll")), "generated plugin dll exists");
            Check.True(ReferenceEquals(ModPackageRegistry.Of(assembly), package), "ModPackageRegistry.Of(package assembly)");
            Check.True(CLAPI.Modules.PluginAssemblies.Contains(assembly), "Modules.PluginAssemblies contains the package assembly");
            Check.True(CLAPI.Modules.IsLoaded(MainId), "Modules.IsLoaded(cltest.main)");
            Check.True(CLAPI.Modules.Packages.Contains(package), "Modules.Packages contains the package");
        }

        [Test(Stage.Startup, "Res 装进 content/Res/<Id>，Data/<模块> 装进 content/<模块>/<Id>", Order = 4)]
        static void ResAndData()
        {
            ModPackage package = Main;
            string res = Check.NotNull(package.ResDirectory, "ResDirectory");
            Check.Equal(Path.GetFullPath(Path.Combine(CLAPI.Paths.ContentDir, "Res", MainId)), Path.GetFullPath(res), "ResDirectory is content/Res/<Id>");
            Check.Equal("root", File.ReadAllText(Path.Combine(res, "probe.txt")).Trim(), "Res/probe.txt");

            string data = Check.NotNull(package.DataDirectoryOf("CLTest"), "DataDirectoryOf(CLTest)");
            Check.Equal(Path.GetFullPath(Path.Combine(CLAPI.Paths.ContentDir, "CLTest", MainId)), Path.GetFullPath(data), "DataDirectoryOf is content/<module>/<Id>");
            Check.True(File.Exists(Path.Combine(data, "sample.txt")), "Data/CLTest/sample.txt installed");

            Check.Equal(Path.GetFullPath(res), Path.GetFullPath(CLAPI.Paths.DefaultResRootOf(typeof(TestMod).Assembly)), "Paths.DefaultResRootOf(package assembly)");
        }

        [Test(Stage.Startup, "预加载器：本次运行过，状态文件与产物一致", Order = 9)]
        static void Preloader()
        {
            ModsState state = Check.NotNull(ModStateFile.Read(ModLayout.StateFile), "mods-state.xml");
            Check.Equal(Process.GetCurrentProcess().Id, state.ProcessId, "state file written by this process");
            Check.Equal(Application.version, state.GameVersion, "preloader game version");
            Check.True(!state.GameVersionMismatch, "no game version mismatch");

            ModPackageRecord main = Check.NotNull(state.Packages.FirstOrDefault(p => p.Id == MainId), "cltest.main in the state file");
            ModInstallRecord install = Check.NotNull(main.Install, "cltest.main install record");
            Check.True(install.Hash != null && install.Hash.Length == 32, "MD5 recorded: " + install.Hash);
            Check.True(install.Assemblies.Contains("CLTest.dll"), "CLTest.dll recorded");
            Check.True(install.Files.All(f => File.Exists(ModLayout.FromStatePath(f))), "every recorded file exists");

            // 没装的包（禁用、循环依赖、较旧的同 Id 包、别的游戏版本的包）都没有插件目录，也没有内容目录。
            foreach (string id in new[] { "cltest.disabled", "cltest.cyclea", "cltest.cycleb", "cltest.dup2", "cltest.oldgame", "cltest.badversion" })
            {
                Check.True(!Directory.Exists(ModLayout.PluginDirectoryOf(id)), $"no plugin directory for {id}");
                Check.True(!Directory.Exists(ModLayout.ContentDirectoryOf("Res", id)), $"no content directory for {id}");
            }

            // 插件根里只有本次装好的包。
            var installed = new HashSet<string>(state.Packages.Where(p => p.State == ModRecordState.Installed).Select(p => p.Id), StringComparer.OrdinalIgnoreCase);
            foreach (string dir in Directory.GetDirectories(CLAPI.Paths.ModPluginsDir))
            {
                Check.True(installed.Contains(Path.GetFileName(dir)), "unexpected plugin directory " + dir);
            }
        }

        [Test(Stage.Startup, "加载失败告知页：原因分类与文案", Order = 10)]
        static void FailureNotice()
        {
            var expected = new (string Source, ModProblemKind Kind)[]
            {
                ("CLTest.BadVersion", ModProblemKind.Manifest),
                ("CLTest.CycleA", ModProblemKind.Cycle),
                ("CLTest.MissingDep", ModProblemKind.MissingDependency),
                ("CLTest.TooLow", ModProblemKind.DependencyVersion),
                ("CLTest.Chained", ModProblemKind.DependencyNotLoaded),
            };

            var problems = new List<string>();
            foreach (var (source, kind) in expected)
            {
                ModPackage package = BySource(source);
                if (package == null)
                {
                    problems.Add($"{source}: not found in Mods/ (deploy the fixtures)");
                    continue;
                }

                if (package.ProblemKind != kind)
                {
                    problems.Add($"{source}: kind {package.ProblemKind}, expected {kind}");
                }

                string reason = CLModLoadNotice.Reason(package);
                if (string.IsNullOrEmpty(reason) || reason.StartsWith("cl.notice.", StringComparison.Ordinal))
                {
                    problems.Add($"{source}: reason text <{reason}>");
                }
            }

            Check.True(problems.Count == 0, string.Join("; ", problems));
        }

        static bool IsUnder(string path, string dir)
            => Path.GetFullPath(path).StartsWith(Path.GetFullPath(dir).TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        [Test(Stage.Startup, "ResAPI：MountDefault 挂到包的 Res/", Order = 5)]
        static void ResMount()
        {
            ModResources resources = ResAPI.For(MainId).MountDefault();
            using IResourceLease<byte[]> lease = resources.Bytes("probe.txt");
            Check.Equal("root", Encoding.UTF8.GetString(lease.Value).Trim(), "Bytes(probe.txt)");
        }

        /// <summary>
        /// Fixtures 目录里每个包应被判成的状态，以及 Problem 里应出现的关键字；状态为 null 表示应被忽略、不在列表里
        /// （不支持当前游戏版本的包、同 Id 里版本较旧的包）。
        /// </summary>
        static readonly (string Source, ModPackageState? State, string Problem)[] Expectations =
        {
            ("CLTest.DataOnly", ModPackageState.Loaded, null),
            ("CLTest.Disabled.disabled", ModPackageState.Disabled, null),
            ("CLTest.BadVersion", ModPackageState.Invalid, "is not a valid semantic version"),
            ("CLTest.Reserved", ModPackageState.Invalid, "is reserved"),
            ("CLTest.NoAbout", ModPackageState.Invalid, "About/About.xml not found"),
            ("CLTest.ShortGameVersion", ModPackageState.Invalid, "is not a single full game version"),
            ("CLTest.OldGame", null, null),
            ("CLTest.MissingDep", ModPackageState.NotLoaded, "Missing dependency 'cltest.nonexistent'"),
            ("CLTest.TooLow", ModPackageState.NotLoaded, "Requires 'cltest.main' >=9.0.0"),
            ("CLTest.Chained", ModPackageState.NotLoaded, "Dependency 'cltest.missingdep' was not loaded"),
            ("CLTest.CycleA", ModPackageState.Failed, "Circular dependency"),
            ("CLTest.CycleB", ModPackageState.Failed, "Circular dependency"),
            ("CLTest.DupA", null, null),
            ("CLTest.DupB", ModPackageState.Loaded, null),
            ("CLTest.Dup2Old", null, null),
            ("CLTest.Dup2New.disabled", ModPackageState.Disabled, null),
        };

        [Test(Stage.Startup, "Fixtures：各种问题包的状态与原因", Order = 6)]
        static void Fixtures()
        {
            var problems = new List<string>();
            foreach (var (source, state, problem) in Expectations)
            {
                ModPackage package = BySource(source);
                if (state == null)
                {
                    if (package != null)
                    {
                        problems.Add($"{source}: should be ignored, but is listed as {package.State}");
                    }

                    continue;
                }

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
                bool expectProblem = state is ModPackageState.Invalid or ModPackageState.Failed or ModPackageState.NotLoaded;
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
            Check.True(File.Exists(Path.Combine(package.DataDirectoryOf("CLTest"), "hello.txt")), "Data/CLTest/hello.txt installed into content/CLTest/");
            Check.True(Directory.Exists(package.PluginDirectory), "plugin directory exists for a package without code");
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
