using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.Mono.Bootstrap;

namespace CradleLoader.Loader.Packages
{
    /// <summary>
    /// 模组包在 CradleLoader 本体这一侧的流程。包已由预加载器（CradleLoader.Preloader）在 BepInEx 扫描插件之前装好，
    /// 由 BepInEx 当作普通插件按依赖顺序加载；生成的插件都依赖 CradleLoader，所以 CradleLoader 的 Awake 一定在它们之前。这里只做三件事：
    /// Awake 时读状态文件建包列表（模组自己的 Awake 里就能查到自己的包）；BepInEx 每加载一个包就记下来；全部加载完后对账，给没加载上的包找原因。
    /// </summary>
    internal static class ModPackageLoader
    {
        /// <summary>保护下面两张表：AssemblyResolve 可能在别的线程触发。</summary>
        static readonly object sync = new();

        /// <summary>程序集简单名 → 所属的包与它在插件目录里的 dll 路径。</summary>
        static readonly Dictionary<string, (ModPackage Package, string Path)> filesByName = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>完整路径 → 已加载的程序集，同一个文件只 LoadFrom 一次。</summary>
        static readonly Dictionary<string, Assembly> assembliesByPath = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>由 Plugin.Awake 在版本检查通过后调用：读状态文件建包列表，订阅 BepInEx 的插件加载事件。</summary>
        internal static void Install()
        {
            ModsState state = ReadState();
            List<ModPackage> packages = state?.Packages.Select(ToPackage).ToList() ?? [];
            ModPackageRegistry.SetAll(packages);
            PluginFileRegistry.Load(state);
            RegisterAssemblyFiles(packages);
            AppDomain.CurrentDomain.AssemblyResolve += ResolveFromPackages;

            if (UnityChainloader.Instance == null)
            {
                Plugin.Logger.LogError("[CradleLoader] Mod packages are not tracked: the BepInEx chainloader is not available.");
                return;
            }

            UnityChainloader.Instance.PluginLoaded += OnPluginLoaded;
            UnityChainloader.Instance.Finished += OnFinished;
        }

        /// <summary>由 Plugin.Start 在各模块初始化完之后调用：通知各包的入口类数据已就绪。</summary>
        internal static void NotifyDataLoaded()
        {
            foreach (ModPackage package in ModPackageRegistry.Loaded)
            {
                if (package.Plugin?.Instance is CLMod mod)
                {
                    // 出错时报告里写明是哪个包的 OnDataLoaded。
                    CLAPI.Errors.Guard(
                        mod.InvokeDataLoaded,
                        $"running OnDataLoaded of mod package {package.Id}");
                }
            }
        }

        /// <summary>
        /// 读预加载器写的状态文件。没有文件说明预加载器没装；文件不是本进程写的说明预加载器这次没跑起来。
        /// 两种情况都记一条错误（标题画面的错误告知页会列出来），后者仍按旧状态建列表：plugins 里的产物就是那时装的。
        /// </summary>
        static ModsState ReadState()
        {
            string path = ModLayout.StateFile;
            ModsState state;
            try
            {
                state = ModStateFile.Read(path);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "reading the mod package state written by CradleLoader.Preloader");
                return null;
            }

            if (state == null)
            {
                CLAPI.Errors.Report(
                    new FileNotFoundException($"{path} is missing or unreadable. Is BepInEx/patchers/CradleLoader/CradleLoader.Preloader.dll installed? Mod packages are not loaded without it.", path),
                    "reading the mod package state written by CradleLoader.Preloader");
                return null;
            }

            if (state.ProcessId != Process.GetCurrentProcess().Id)
            {
                CLAPI.Errors.Report(
                    new InvalidOperationException("CradleLoader.Preloader did not run in this session (see the preloader messages in BepInEx/LogOutput.log); the mod package list is the one from an earlier start."),
                    "reading the mod package state written by CradleLoader.Preloader");
            }
            else if (state.GameVersionMismatch)
            {
                // CradleLoader 自己认为版本对得上（否则走不到这里），预加载器却判定不符、一个包都没装：两边读到的版本不一致，要让玩家知道。
                CLAPI.Errors.Report(
                    new InvalidOperationException($"CradleLoader.Preloader (built for {state.GameVersion}) decided that the game version does not match and installed no mod package."),
                    "reading the mod package state written by CradleLoader.Preloader");
            }

            return state;
        }

        static ModPackage ToPackage(ModPackageRecord record)
        {
            var package = new ModPackage
            {
                Id = record.Id,
                Name = record.Name ?? record.Id ?? ModLayout.DisplayNameOf(Path.GetFileName(record.SourcePath ?? "")),
                Version = record.Version,
                Author = record.Author,
                Description = record.Description,
                Url = record.Url,
                GameVersion = record.GameVersion,
                Dependencies = record.Dependencies.Select(d => new ModDependency(d.Id, d.VersionRange)).ToList(),
                SourcePath = record.SourcePath,
                IsFolder = record.IsFolder,
                Enabled = record.Enabled,
                Problem = record.Problem,
                ProblemKind = record.ProblemKind,
                ProblemSubject = record.ProblemSubject,
                State = record.State switch
                {
                    ModRecordState.Installed => ModPackageState.Pending,
                    ModRecordState.Disabled => ModPackageState.Disabled,
                    ModRecordState.Failed => ModPackageState.Failed,
                    _ => ModPackageState.Invalid,
                },
            };

            if (record.State == ModRecordState.Installed && record.Id != null)
            {
                string dir = ModLayout.PluginDirectoryOf(record.Id);
                package.PluginDirectory = dir;
                package.AssemblyFiles = record.Install?.Assemblies.Select(a => Path.Combine(dir, a)).ToList() ?? [];
            }

            return package;
        }

        /// <summary>登记各包插件目录里的程序集文件，供 AssemblyResolve 查找。预加载器已保证各包之间不重名。</summary>
        static void RegisterAssemblyFiles(List<ModPackage> packages)
        {
            lock (sync)
            {
                foreach (ModPackage package in packages)
                {
                    foreach (string path in package.AssemblyFiles)
                    {
                        string name = Path.GetFileNameWithoutExtension(path);
                        if (!filesByName.ContainsKey(name))
                        {
                            filesByName[name] = (package, path);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// BepInEx 每加载完一个插件调用一次（这时它的 Awake 已经跑过）。是为模组包生成的插件时，标记已加载并加载包里其余的程序集。
        /// 不能往外抛异常：BepInEx 会把这算成该插件加载失败。
        /// </summary>
        static void OnPluginLoaded(PluginInfo info)
        {
            try
            {
                ModPackage package = ModPackageRegistry.Find(info.Metadata.GUID);
                if (package == null || package.State != ModPackageState.Pending || !ModLayout.IsUnder(info.Location, package.PluginDirectory))
                {
                    return;
                }

                package.Plugin = info;
                package.Assemblies = LoadPackageAssemblies(package);
                package.State = ModPackageState.Loaded;
                ModPackageRegistry.MarkLoaded(package);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, $"registering the loaded mod package {info?.Metadata?.GUID}");
            }
        }

        static void OnFinished()
        {
            try
            {
                Reconcile();
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "checking which mod packages were loaded");
            }
        }

        /// <summary>主线程：预加载器装好了、BepInEx 却没加载的包，查出原因。</summary>
        static void Reconcile()
        {
            Dictionary<string, PluginInfo> plugins = UnityChainloader.Instance.Plugins;

            // 先统一标成 NotLoaded，再查原因（查依赖时要用到各包的最终状态）。
            List<ModPackage> notLoaded = ModPackageRegistry.All.Where(p => p.State == ModPackageState.Pending).ToList();
            foreach (ModPackage package in notLoaded)
            {
                if (package.Plugin != null)
                {
                    // 包自己的插件已经加载，只是后面登记程序集时出错：不是 Id 冲突（插件表里的同 Id 项就是它自己）。
                    package.State = ModPackageState.Failed;
                    SetProblem(package, ModProblemKind.Install, null,
                        "The mod package's plugin was loaded, but registering its assemblies failed; see the log for details.");
                }
                else if (plugins.TryGetValue(package.Id, out PluginInfo other))
                {
                    // 同 GUID 的普通插件版本更高，BepInEx 加载了它而不是这个包。
                    package.State = ModPackageState.Invalid;
                    SetProblem(package, ModProblemKind.IdConflict, other.Metadata.Name,
                        $"Id '{package.Id}' is already used by the BepInEx plugin '{other.Metadata.Name}'.");
                }
                else
                {
                    package.State = ModPackageState.NotLoaded;
                }
            }

            foreach (ModPackage package in notLoaded.Where(p => p.State == ModPackageState.NotLoaded))
            {
                Diagnose(package, plugins);
            }

            LogSummary(ModPackageRegistry.All);
        }

        /// <summary>
        /// 加载包插件目录里的程序集（按文件名排序）。入口类所在的那个早已随插件加载，这里补上其余的，供各模块扫描。
        /// 只有 BepInEx 真正加载了的包才走到这里，没加载的包的代码不会进进程。
        /// </summary>
        static List<Assembly> LoadPackageAssemblies(ModPackage package)
        {
            var result = new List<Assembly>();
            foreach (string path in package.AssemblyFiles.OrderBy(p => Path.GetFileName(p), StringComparer.Ordinal))
            {
                Assembly assembly;
                try
                {
                    assembly = LoadFile(path);
                }
                catch (Exception ex)
                {
                    // 只跳过这一个文件，其余程序集照常加载。
                    CLAPI.Errors.Report(ex, $"loading {Path.GetFileName(path)} of mod package '{package.Id}'; that file is skipped");
                    continue;
                }

                if (ModLayout.IsUnder(assembly.Location, package.PluginDirectory))
                {
                    result.Add(assembly);
                }
                else
                {
                    Plugin.Logger.LogInfo($"[CradleLoader] {Path.GetFileName(path)} of mod package '{package.Id}' is not loaded from the package: an assembly with the same name is already loaded from {assembly.Location}.");
                }
            }

            return result;
        }

        /// <summary>按完整路径加载程序集，同一个文件只加载一次。</summary>
        static Assembly LoadFile(string path)
        {
            string full = Path.GetFullPath(path);
            lock (sync)
            {
                if (!assembliesByPath.TryGetValue(full, out Assembly assembly))
                {
                    assembly = Assembly.LoadFrom(full);
                    assembliesByPath[full] = assembly;
                }

                return assembly;
            }
        }

        /// <summary>BepInEx 没加载某个包时，按它的依赖查出最可能的原因，给一句话。</summary>
        static void Diagnose(ModPackage package, Dictionary<string, PluginInfo> plugins)
        {
            foreach (ModDependency dependency in package.Dependencies)
            {
                if (!plugins.TryGetValue(dependency.Id, out PluginInfo info))
                {
                    ModPackage other = ModPackageRegistry.Find(dependency.Id);
                    if (other != null)
                    {
                        SetProblem(package, ModProblemKind.DependencyNotLoaded, dependency.Id, $"Dependency '{dependency.Id}' was not loaded ({other.State}).");
                    }
                    else
                    {
                        SetProblem(package, ModProblemKind.MissingDependency, dependency.Id, $"Missing dependency '{dependency.Id}'.");
                    }

                    return;
                }

                if (dependency.VersionRange != null && !VersionSatisfies(info, dependency.VersionRange))
                {
                    SetProblem(package, ModProblemKind.DependencyVersion, dependency.Id,
                        $"Requires '{dependency.Id}' {dependency.VersionRange}, but version {info.Metadata.Version} is installed.");
                    return;
                }
            }

            SetProblem(package, ModProblemKind.Other, null, "BepInEx did not load the generated plugin; see BepInEx/LogOutput.log.");
        }

        static void SetProblem(ModPackage package, ModProblemKind kind, string subject, string problem)
        {
            package.ProblemKind = kind;
            package.ProblemSubject = subject;
            package.Problem = problem;
        }

        /// <summary>插件版本是否满足范围。范围本身写坏了就当满足，不让诊断过程再抛错。</summary>
        static bool VersionSatisfies(PluginInfo info, string range)
        {
            try
            {
                return SemanticVersioning.Range.Parse(range).IsSatisfied(info.Metadata.Version);
            }
            catch (Exception)
            {
                return true;
            }
        }

        static void LogSummary(IReadOnlyList<ModPackage> packages)
        {
            int loaded = packages.Count(p => p.State == ModPackageState.Loaded);
            int disabled = packages.Count(p => p.State == ModPackageState.Disabled);
            Plugin.Logger.LogMessage($"[CradleLoader] Mod packages: {loaded} loaded, {disabled} disabled, {packages.Count - loaded - disabled} not loaded.");

            foreach (ModPackage package in packages)
            {
                if (package.State is ModPackageState.Invalid or ModPackageState.Failed or ModPackageState.NotLoaded)
                {
                    Plugin.Logger.LogWarning($"[CradleLoader] Mod package '{Path.GetFileName(package.SourcePath)}' is {package.State}: {package.Problem}");
                }
            }
        }

        /// <summary>
        /// 包里的程序集依赖别的包的程序集时由这里找到；查不到返回 null。在任意线程上可能被调用。
        /// 只从装好且没判定失败的包里找（BepInEx 自己的解析器排在前面，通常已经先找到了）。
        /// </summary>
        static Assembly ResolveFromPackages(object sender, ResolveEventArgs args)
        {
            try
            {
                string name = new AssemblyName(args.Name).Name;
                string path;
                lock (sync)
                {
                    if (!filesByName.TryGetValue(name, out (ModPackage Package, string Path) file)
                        || file.Package.State is not (ModPackageState.Pending or ModPackageState.Loaded))
                    {
                        return null;
                    }

                    path = file.Path;
                }

                return LoadFile(path);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] Could not resolve '{args.Name}' from mod packages: {ex.Message}");
                return null;
            }
        }
    }
}
