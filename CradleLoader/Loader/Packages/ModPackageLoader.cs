using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Unity.Mono.Bootstrap;

namespace CradleLoader.Loader.Packages
{
    /// <summary>在 BepInEx 加载完普通插件之后加载全部模组包。</summary>
    internal static class ModPackageLoader
    {
        /// <summary>保护下面两张表：AssemblyResolve 可能在别的线程触发。</summary>
        static readonly object sync = new();

        static bool installed;

        /// <summary>程序集简单名（文件名去扩展名）→ 包 Assemblies/ 里的 dll 路径。</summary>
        static readonly Dictionary<string, string> pathsByName = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>完整路径 → 已加载的程序集，同一个文件只 LoadFrom 一次。</summary>
        static readonly Dictionary<string, Assembly> assembliesByPath = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>由 Plugin.Awake 在版本检查通过后调用：订阅 BepInEx 的 Finished 事件。</summary>
        internal static void Install()
        {
            if (installed)
            {
                return;
            }
            installed = true;

            if (UnityChainloader.Instance == null)
            {
                Plugin.Logger.LogError("[CradleLoader] Mod packages are not loaded: the BepInEx chainloader is not available.");
                return;
            }

            UnityChainloader.Instance.Finished += OnFinished;
        }

        /// <summary>由 Plugin.Start 在各模块初始化完之后调用：通知各包的入口类数据已就绪。</summary>
        internal static void NotifyDataLoaded()
        {
            foreach (ModPackage package in ModPackageRegistry.Loaded)
            {
                if (package.Plugin?.Instance is CLMod mod)
                {
                    // Guard 默认把 mod.InvokeDataLoaded 记在 CradleLoader 头上，这里显式点名入口类所在的程序集。
                    CLAPI.Errors.Guard(
                        mod.InvokeDataLoaded,
                        $"running OnDataLoaded of mod package {package.Id}",
                        mod.GetType().BaseType.Assembly);
                }
            }
        }

        static void OnFinished()
        {
            try
            {
                LoadAll();
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "loading mod packages");
            }
        }

        /// <summary>主线程：扫描、解包、生成插件，交给 BepInEx 加载，最后汇总。</summary>
        static void LoadAll()
        {
            List<ModPackage> packages = ModPackageScanner.Scan();
            ModPackageRegistry.SetAll(packages);
            AppDomain.CurrentDomain.AssemblyResolve += ResolveFromPackages;

            // 第一轮：查 Id 是否和已加载的插件重复，解包，登记程序集文件名。
            var unpacked = new List<ModPackage>();
            foreach (ModPackage package in packages)
            {
                if (package.State != ModPackageState.Pending)
                {
                    continue;
                }

                try
                {
                    if (UnityChainloader.Instance.Plugins.TryGetValue(package.Id, out PluginInfo existing))
                    {
                        package.State = ModPackageState.Invalid;
                        package.Problem = $"Id '{package.Id}' is already used by the BepInEx plugin '{existing.Metadata.Name}'.";
                        continue;
                    }

                    ModPackageCache.Materialize(package);
                    RegisterAssemblyNames(package);
                    unpacked.Add(package);
                }
                catch (Exception ex)
                {
                    Fail(package, ex);
                }
            }

            // 禁用的和有问题的包的缓存也保留，省得它们恢复后重新解包。
            ModPackageCache.RemoveStale(packages.Where(p => p.Id != null).Select(p => p.Id).ToList());

            // 第二轮：加载程序集，找入口类，生成插件 dll。
            var pluginDirectories = new List<string>();
            foreach (ModPackage package in unpacked)
            {
                try
                {
                    List<Assembly> assemblies = LoadPackageAssemblies(package);
                    package.Assemblies = assemblies;

                    Type entry = FindEntryType(assemblies);
                    pluginDirectories.Add(ModPluginGenerator.Generate(package, entry));

                    if (Directory.Exists(package.AssembliesDirectory))
                    {
                        TypeLoader.SearchDirectories.Add(package.AssembliesDirectory);
                    }
                }
                catch (Exception ex)
                {
                    Fail(package, ex);
                }
            }

            // 交给 BepInEx：它按依赖排序，返回的顺序就是加载顺序。
            if (pluginDirectories.Count > 0)
            {
                try
                {
                    foreach (PluginInfo info in UnityChainloader.Instance.LoadPlugins(pluginDirectories.ToArray()))
                    {
                        ModPackage package = ModPackageRegistry.Find(info.Metadata.GUID);
                        if (package != null && package.State == ModPackageState.Pending)
                        {
                            package.Plugin = info;
                            package.State = ModPackageState.Loaded;
                            ModPackageRegistry.MarkLoaded(package);
                        }
                    }
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, "loading the generated mod package plugins");
                }
            }

            // 还没加载的：先统一标成 NotLoaded，再查原因（查依赖时要用到各包的最终状态）。
            List<ModPackage> notLoaded = unpacked.Where(p => p.State == ModPackageState.Pending).ToList();
            foreach (ModPackage package in notLoaded)
            {
                package.State = ModPackageState.NotLoaded;
            }
            foreach (ModPackage package in notLoaded)
            {
                package.Problem = Diagnose(package);
            }

            LogSummary(packages);
        }

        /// <summary>把包的程序集文件名登记进表，供 AssemblyResolve 查找。重名时先到先得。</summary>
        static void RegisterAssemblyNames(ModPackage package)
        {
            string dir = package.AssembliesDirectory;
            if (!Directory.Exists(dir))
            {
                return;
            }

            foreach (string path in Directory.GetFiles(dir, "*.dll").OrderBy(p => Path.GetFileName(p), StringComparer.Ordinal))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                lock (sync)
                {
                    if (pathsByName.TryGetValue(name, out string existing))
                    {
                        Plugin.Logger.LogWarning($"[CradleLoader] Assembly '{name}' of mod package '{package.Id}' is ignored: '{existing}' with the same name came first.");
                        continue;
                    }

                    pathsByName[name] = path;
                }
            }
        }

        /// <summary>
        /// 加载包 Assemblies/ 顶层的 dll（按文件名排序）。同名程序集早已从别处加载时，LoadFrom 返回的不是这个包的，跳过。
        /// </summary>
        static List<Assembly> LoadPackageAssemblies(ModPackage package)
        {
            var result = new List<Assembly>();
            string dir = package.AssembliesDirectory;
            if (!Directory.Exists(dir))
            {
                return result;
            }

            foreach (string path in Directory.GetFiles(dir, "*.dll").OrderBy(p => Path.GetFileName(p), StringComparer.Ordinal))
            {
                Assembly assembly = LoadFile(path);
                if (IsUnder(assembly.Location, dir))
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

        /// <summary>在包的程序集里找入口类（CLMod 的子类）；没有就用 CLMod 本身。不合规时抛 <see cref="ModPackageException"/>。</summary>
        static Type FindEntryType(List<Assembly> assemblies)
        {
            var candidates = new List<Type>();
            foreach (Assembly assembly in assemblies)
            {
                foreach (Type type in TypesOf(assembly))
                {
                    if (type.IsDefined(typeof(BepInPlugin), false))
                    {
                        throw new ModPackageException($"Type '{type.FullName}' has [BepInPlugin]. A mod package must not declare its own BepInEx plugin; derive the entry class from CLMod instead.");
                    }

                    if (type.IsClass && !type.IsAbstract && typeof(CLMod).IsAssignableFrom(type))
                    {
                        candidates.Add(type);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                return typeof(CLMod);
            }

            if (candidates.Count > 1)
            {
                throw new ModPackageException("More than one entry class derives from CLMod: "
                    + string.Join(", ", candidates.Select(t => t.FullName)) + ". A mod package can have only one.");
            }

            Type entry = candidates[0];
            if (!entry.IsVisible)
            {
                throw new ModPackageException($"Entry class '{entry.FullName}' must be public.");
            }

            if (entry.IsSealed)
            {
                throw new ModPackageException($"Entry class '{entry.FullName}' must not be sealed.");
            }

            if (entry.ContainsGenericParameters)
            {
                throw new ModPackageException($"Entry class '{entry.FullName}' must not be generic.");
            }

            ConstructorInfo ctor = entry.GetConstructor(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (ctor == null || !(ctor.IsPublic || ctor.IsFamily || ctor.IsFamilyOrAssembly))
            {
                throw new ModPackageException($"Entry class '{entry.FullName}' must have a public or protected parameterless constructor.");
            }

            return entry;
        }

        /// <summary>程序集里的类型；有的类型加载不了时只用能加载的那部分，并记一条 warning。</summary>
        static IEnumerable<Type> TypesOf(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] Some types in '{assembly.GetName().Name}' could not be loaded and are ignored.");
                return ex.Types.Where(t => t != null);
            }
        }

        /// <summary>BepInEx 没加载某个包时，按它的依赖查出最可能的原因，给一句话。</summary>
        static string Diagnose(ModPackage package)
        {
            var plugins = UnityChainloader.Instance.Plugins;
            foreach (ModDependency dependency in package.Dependencies)
            {
                if (!plugins.TryGetValue(dependency.Id, out PluginInfo info))
                {
                    ModPackage other = ModPackageRegistry.Find(dependency.Id);
                    return other != null
                        ? $"Dependency '{dependency.Id}' was not loaded ({other.State})."
                        : $"Missing dependency '{dependency.Id}'.";
                }

                if (dependency.VersionRange != null && !VersionSatisfies(info, dependency.VersionRange))
                {
                    return $"Requires '{dependency.Id}' {dependency.VersionRange}, but version {info.Metadata.Version} is installed.";
                }
            }

            return "BepInEx did not load the generated plugin; see BepInEx/LogOutput.log.";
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

        /// <summary>出错：记下原因。清单或包内容的问题只记一行；其它异常带上完整堆栈。</summary>
        static void Fail(ModPackage package, Exception exception)
        {
            package.State = ModPackageState.Failed;
            string file = Path.GetFileName(package.SourcePath);
            if (exception is ModPackageException)
            {
                package.Problem = exception.Message;
                Plugin.Logger.LogError($"[CradleLoader] Mod package '{file}' failed: {exception.Message}");
            }
            else
            {
                package.Problem = $"{exception.GetType().Name}: {exception.Message}";
                Plugin.Logger.LogError($"[CradleLoader] Mod package '{file}' failed:\n{exception}");
            }
        }

        static void LogSummary(List<ModPackage> packages)
        {
            int loaded = packages.Count(p => p.State == ModPackageState.Loaded);
            int disabled = packages.Count(p => p.State == ModPackageState.Disabled);
            Plugin.Logger.LogMessage($"[CradleLoader] Mod packages: {loaded} loaded, {disabled} disabled, {packages.Count - loaded - disabled} not loaded.");

            foreach (ModPackage package in packages)
            {
                if (package.State is ModPackageState.Invalid or ModPackageState.Unsupported or ModPackageState.Failed or ModPackageState.NotLoaded)
                {
                    Plugin.Logger.LogWarning($"[CradleLoader] Mod package '{Path.GetFileName(package.SourcePath)}' is {package.State}: {package.Problem}");
                }
            }
        }

        /// <summary>路径是否在目录之下（不含目录本身）。</summary>
        static bool IsUnder(string path, string dir)
        {
            string root = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>包里的程序集依赖别的包的程序集时由这里找到；查不到返回 null。在任意线程上可能被调用。</summary>
        static Assembly ResolveFromPackages(object sender, ResolveEventArgs args)
        {
            try
            {
                string name = new AssemblyName(args.Name).Name;
                string path;
                lock (sync)
                {
                    if (!pathsByName.TryGetValue(name, out path))
                    {
                        return null;
                    }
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
