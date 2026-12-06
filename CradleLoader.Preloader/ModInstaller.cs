using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using BepInEx;
using CradleLoader.Loader.Packages;
using Mono.Cecil;

namespace CradleLoader.Preloader
{
    /// <summary>
    /// 预加载阶段的整理流程：扫描 <c>Mods/</c>，找循环依赖，按 MD5 判断哪些包要（重新）装，装包、删掉不再需要的产物，写状态文件。
    /// 装一个包 = 包里的 dll 和生成的插件 dll 放进 <c>plugins/CradleLoader.Mods/&lt;Id&gt;/</c>，
    /// <c>Res/</c> 放进 <c>content/Res/&lt;Id&gt;/</c>，<c>Data/&lt;模块名&gt;/</c> 放进 <c>content/&lt;模块名&gt;/&lt;Id&gt;/</c>。
    /// </summary>
    internal static class ModInstaller
    {
        const string AssembliesFolder = "Assemblies";
        const string ResFolder = "Res";
        const string DataFolder = "Data";

        /// <summary>整理一遍。<paramref name="gameVersion"/> 是预加载器编译时针对的游戏版本，<paramref name="runningVersion"/> 是从游戏文件读到的版本（读不到为 null）。</summary>
        internal static void Run(string gameVersion, string runningVersion)
        {
            ModsState previous = ReadPrevious();
            var state = new ModsState
            {
                Loader = Fingerprint(gameVersion),
                GameVersion = gameVersion,
                ProcessId = Process.GetCurrentProcess().Id,
            };

            // 普通 BepInEx 插件：先执行上次在模组管理页提的启停请求（改名），再扫描，结果写进状态文件。要在下面列 plugins 里的程序集之前做。
            state.Plugins.AddRange(PluginScanner.Run(ModLayout.PluginsDir, ModLayout.PluginTogglesFile, ModLayout.ModPluginsDir,
                new[] { Paths.BepInExAssemblyDirectory, Paths.ManagedPath }, message => ModPreloader.Logger.LogWarning(message)));

            Dictionary<string, ModInstallRecord> previousInstalls = PreviousInstalls(previous);
            bool sameLoader = previous != null && previous.Loader == state.Loader;

            // 装错了版本：CradleLoader 本体这次不会启动，模组包也一个都不装，上次装的全部撤掉。
            if (gameVersion != null && runningVersion != null && !string.Equals(gameVersion, runningVersion, StringComparison.OrdinalIgnoreCase))
            {
                ModPreloader.Logger.LogError($"This CradleLoader build targets AliceInCradle {gameVersion}, but the game is {runningVersion}. No mod package is installed this session.");
                state.GameVersionMismatch = true;
                Sweep(new HashSet<string>());
                WriteState(state);
                return;
            }

            List<ModPackageRecord> packages = ModScanner.Scan(gameVersion);
            state.Packages.AddRange(packages);

            List<ModPackageRecord> candidates = packages.Where(p => p.State == ModRecordState.Installed).ToList();
            FailCycles(candidates);
            candidates = new ModDependencyGraph(candidates.Where(p => p.State == ModRecordState.Installed)).InstallOrder();

            // 先判断哪些包没变：没变的直接沿用上次的产物，并占住它们的程序集名。
            Dictionary<string, string> external = ExternalAssemblies();
            var owners = new Dictionary<string, ModPackageRecord>(StringComparer.OrdinalIgnoreCase);
            var changed = new List<ModPackageRecord>();
            foreach (ModPackageRecord package in candidates)
            {
                string hash;
                try
                {
                    hash = ModSource.Hash(package.SourcePath, package.IsFolder);
                }
                catch (Exception ex)
                {
                    Fail(package, ex);
                    continue;
                }

                if (sameLoader && previousInstalls.TryGetValue(package.Id, out ModInstallRecord old) && old.Hash == hash && IsIntact(old))
                {
                    package.Install = old;
                    foreach (string file in old.Assemblies)
                    {
                        owners[Path.GetFileNameWithoutExtension(file)] = package;
                    }
                }
                else
                {
                    package.Install = new ModInstallRecord { Hash = hash };
                    changed.Add(package);
                }
            }

            // 没变的包当初让给别人的程序集，如果现在没人提供了，也要重装。
            foreach (ModPackageRecord package in candidates.Where(p => p.Install != null && !changed.Contains(p)).ToList())
            {
                if (package.Install.SkippedAssemblies.Any(name => !external.ContainsKey(name) && !(owners.TryGetValue(name, out ModPackageRecord owner) && owner != package)))
                {
                    foreach (string file in package.Install.Assemblies)
                    {
                        owners.Remove(Path.GetFileNameWithoutExtension(file));
                    }

                    package.Install = new ModInstallRecord { Hash = package.Install.Hash };
                    changed.Add(package);
                }
            }

            // 先撤：这次不装的、要重装的，都把上次的产物删掉。
            var kept = new HashSet<string>(candidates.Where(p => p.Install != null && !changed.Contains(p)).Select(p => p.Id), StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, ModInstallRecord> old in previousInstalls)
            {
                if (!kept.Contains(old.Key))
                {
                    RemoveArtifacts(old.Key, old.Value);
                }
            }

            // 再装：按依赖顺序，被依赖的包先装好，后面的包找入口类时才解析得到它的程序集。
            foreach (ModPackageRecord package in candidates.Where(changed.Contains))
            {
                try
                {
                    Install(package, external, owners);
                    ModPreloader.Logger.LogInfo($"Installed mod package '{package.Id}' {package.Version} from {Path.GetFileName(package.SourcePath)}.");
                }
                catch (Exception ex)
                {
                    foreach (string name in owners.Where(o => o.Value == package).Select(o => o.Key).ToList())
                    {
                        owners.Remove(name);
                    }

                    ModInstallRecord partial = package.Install;
                    Fail(package, ex);
                    RemoveArtifacts(package.Id, partial, quiet: true);
                }
            }

            Sweep(new HashSet<string>(packages.Where(p => p.State == ModRecordState.Installed).Select(p => p.Id), StringComparer.OrdinalIgnoreCase));
            WriteState(state);
            LogSummary(packages, changed);
        }

        /// <summary>依赖成环的包都判失败：它们谁也装不上，留着只会让 BepInEx 的依赖排序出错。</summary>
        static void FailCycles(List<ModPackageRecord> candidates)
        {
            foreach (List<ModPackageRecord> cycle in new ModDependencyGraph(candidates).FindCycles())
            {
                string members = string.Join(", ", cycle.Select(p => p.Id));
                foreach (ModPackageRecord package in cycle)
                {
                    package.Fail(ModRecordState.Failed, ModProblemKind.Cycle, $"Circular dependency between {members}: these packages cannot be loaded.");
                }

                ModPreloader.Logger.LogError($"Mod packages {members} depend on each other in a cycle and cannot be loaded.");
            }
        }

        /// <summary>完整装一个包：插件目录、各模块的内容目录、生成的插件。出错时抛异常，调用方负责清理。</summary>
        static void Install(ModPackageRecord package, Dictionary<string, string> external, Dictionary<string, ModPackageRecord> owners)
        {
            ModInstallRecord install = package.Install;
            string pluginDir = ModLayout.PluginDirectoryOf(package.Id);
            ClearPackageDirectories(package.Id);

            using ModSource source = ModSource.Open(package.SourcePath, package.IsFolder);
            var dlls = new List<ModSourceFile>();
            var assemblyExtras = new List<ModSourceFile>();
            var content = new List<(string Module, string Relative, ModSourceFile File)>();
            bool warnedSubfolder = false;
            bool warnedLooseData = false;

            foreach (ModSourceFile file in source.Files())
            {
                string[] parts = file.Path.Split('/');
                if (Is(parts[0], AssembliesFolder))
                {
                    if (parts.Length == 2)
                    {
                        (parts[1].EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? dlls : assemblyExtras).Add(file);
                    }
                    else if (!warnedSubfolder)
                    {
                        warnedSubfolder = true;
                        ModPreloader.Logger.LogWarning($"Mod package '{package.Id}': subfolders of Assemblies/ are ignored ({file.Path}).");
                    }
                }
                else if (Is(parts[0], ResFolder) && parts.Length >= 2)
                {
                    content.Add((ModLayout.ResFolder, string.Join("/", parts.Skip(1)), file));
                }
                else if (Is(parts[0], DataFolder))
                {
                    if (parts.Length >= 3)
                    {
                        if (Is(parts[1], ModLayout.ResFolder))
                        {
                            throw new ModPackageException("Data/Res/ is not allowed: put resources in Res/.");
                        }

                        content.Add((parts[1], string.Join("/", parts.Skip(2)), file));
                    }
                    else if (!warnedLooseData)
                    {
                        warnedLooseData = true;
                        ModPreloader.Logger.LogWarning($"Mod package '{package.Id}': files directly in Data/ are ignored, put them in Data/<module>/ ({file.Path}).");
                    }
                }
            }

            Directory.CreateDirectory(pluginDir);
            install.Directories.Add(ModLayout.ToStatePath(pluginDir));

            using (var resolver = new ModAssemblyResolver(name => owners.TryGetValue(name, out ModPackageRecord owner) && owner != package
                       ? Path.Combine(ModLayout.PluginDirectoryOf(owner.Id), owner.Install.Assemblies.First(a => Is(Path.GetFileNameWithoutExtension(a), name)))
                       : external.TryGetValue(name, out string path) ? path : null))
            {
                var assemblies = new List<AssemblyDefinition>();
                var written = new List<(string Name, ModSourceFile File, byte[] Bytes)>();
                var skipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string generatedName = ModLayout.PluginAssemblyNameOf(package.Id);
                foreach (ModSourceFile dll in dlls)
                {
                    string name = Path.GetFileNameWithoutExtension(dll.Path);
                    if (Is(name, generatedName))
                    {
                        throw new ModPackageException($"Assemblies/{name}.dll uses the name reserved for the generated plugin.");
                    }

                    byte[] bytes = dll.ReadAll();
                    try
                    {
                        assemblies.Add(resolver.Read(bytes));
                    }
                    catch (BadImageFormatException)
                    {
                        // 不是托管程序集（原生库之类）：原样放进去，不参与入口类查找和同名判断。
                        written.Add((null, dll, bytes));
                        continue;
                    }

                    if (external.ContainsKey(name) || (owners.TryGetValue(name, out ModPackageRecord owner) && owner != package))
                    {
                        skipped.Add(name);
                        string by = external.ContainsKey(name) ? "an assembly that is already installed" : $"mod package '{owners[name].Id}'";
                        ModPreloader.Logger.LogWarning($"Mod package '{package.Id}': Assemblies/{name}.dll is not installed, {by} provides an assembly with the same name.");
                        continue;
                    }

                    written.Add((name, dll, bytes));
                }

                var modAssemblies = new HashSet<string>(dlls.Select(d => Path.GetFileNameWithoutExtension(d.Path)), StringComparer.OrdinalIgnoreCase);
                TypeDefinition entry = ModEntryFinder.Find(
                    assemblies,
                    name => !modAssemblies.Contains(name) && !owners.ContainsKey(name) && IsGameOrBepInEx(external, name),
                    package.Id, out bool entryUnresolved);
                string entryAssembly = entry?.Module.Assembly.Name.Name;
                if (entryAssembly != null && skipped.Contains(entryAssembly))
                {
                    throw new ModPackageException($"Assemblies/{entryAssembly}.dll contains the entry class, but another assembly with the same name is already installed. Rename the assembly.");
                }

                foreach ((string name, ModSourceFile file, byte[] bytes) in written)
                {
                    string target = Path.Combine(pluginDir, Path.GetFileName(file.Path));
                    File.WriteAllBytes(target, bytes);
                    install.Files.Add(ModLayout.ToStatePath(target));
                    if (name != null)
                    {
                        install.Assemblies.Add(Path.GetFileName(file.Path));
                        owners[name] = package;
                    }
                }

                // 调试符号、XML 文档等跟着同名的 dll 走：dll 没放进去，它们也不放。
                foreach (ModSourceFile file in assemblyExtras)
                {
                    string fileName = Path.GetFileName(file.Path);
                    if (skipped.Contains(fileName.Split('.')[0]) || skipped.Contains(Path.GetFileNameWithoutExtension(fileName)))
                    {
                        continue;
                    }

                    install.Files.Add(ModLayout.ToStatePath(CopyTo(file, Path.Combine(pluginDir, fileName))));
                }

                install.SkippedAssemblies.AddRange(skipped);
                install.Files.Add(ModLayout.ToStatePath(ModPluginGenerator.Generate(package, entry, pluginDir)));

                // 基类解析不了（多半是依赖的模组包还没装），入口可能没找全：不记哈希，下次启动哈希对不上就重装并重新找。
                if (entryUnresolved)
                {
                    install.Hash = null;
                }
            }

            foreach (IGrouping<string, (string Module, string Relative, ModSourceFile File)> module in content.GroupBy(c => c.Module, StringComparer.OrdinalIgnoreCase))
            {
                string dir = ModLayout.ContentDirectoryOf(module.First().Module, package.Id);
                install.Directories.Add(ModLayout.ToStatePath(dir));
                foreach ((string _, string relative, ModSourceFile file) in module)
                {
                    string target = Path.GetFullPath(Path.Combine(dir, relative.Replace('/', Path.DirectorySeparatorChar)));
                    if (!ModLayout.IsUnder(target, dir))
                    {
                        throw new ModPackageException("Unsafe path in package: " + file.Path);
                    }

                    install.Files.Add(ModLayout.ToStatePath(CopyTo(file, target)));
                }
            }
        }

        static string CopyTo(ModSourceFile file, string target)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            using (Stream input = file.Open())
            using (FileStream output = File.Create(target))
            {
                input.CopyTo(output);
            }

            return target;
        }

        /// <summary>上次的产物都还在（玩家没手动删过）。</summary>
        static bool IsIntact(ModInstallRecord install)
            => install.Files.All(f => File.Exists(ModLayout.FromStatePath(f)));

        /// <summary>删掉一个包的产物目录。只删插件根和内容根之下的目录，状态文件被改坏了也不会删到别处去。<paramref name="quiet"/> 用于清理装到一半失败的包，不另记日志。</summary>
        static void RemoveArtifacts(string id, ModInstallRecord install, bool quiet = false)
        {
            if (install == null)
            {
                return;
            }

            bool removed = false;
            foreach (string dir in install.Directories)
            {
                removed |= DeleteOwnedDirectory(ModLayout.FromStatePath(dir));
            }

            if (removed && !quiet)
            {
                ModPreloader.Logger.LogInfo($"Removed the installed files of mod package '{id}'.");
            }
        }

        /// <summary>装之前清掉这个 Id 名下可能残留的目录（例如上次整理到一半被打断）。</summary>
        static void ClearPackageDirectories(string id)
        {
            DeleteOwnedDirectory(ModLayout.PluginDirectoryOf(id));
            if (Directory.Exists(ModLayout.ContentDir))
            {
                foreach (string module in Directory.GetDirectories(ModLayout.ContentDir))
                {
                    DeleteOwnedDirectory(Path.Combine(module, id));
                }
            }
        }

        /// <summary>插件根与内容根都归预加载器管：不属于本次已装的包的目录和文件都删掉。</summary>
        static void Sweep(HashSet<string> installed)
        {
            SweepRoot(ModLayout.ModPluginsDir, installed);
            if (Directory.Exists(ModLayout.ContentDir))
            {
                foreach (string module in Directory.GetDirectories(ModLayout.ContentDir))
                {
                    SweepRoot(module, installed);
                    if (Directory.GetFileSystemEntries(module).Length == 0)
                    {
                        DeleteOwnedDirectory(module);
                    }
                }
            }
        }

        static void SweepRoot(string root, HashSet<string> installed)
        {
            if (!Directory.Exists(root))
            {
                return;
            }

            // 根本身是联接或符号链接时不枚举：它指向的是别处的文件夹，不是 CradleLoader 建的。
            if (IsLink(root))
            {
                ModPreloader.Logger.LogWarning($"Skipping {root}: it is a link, not a folder created by CradleLoader.");
                return;
            }

            foreach (string dir in Directory.GetDirectories(root))
            {
                if (!installed.Contains(Path.GetFileName(dir)))
                {
                    DeleteOwnedDirectory(dir);
                }
            }

            foreach (string file in Directory.GetFiles(root))
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex)
                {
                    ModPreloader.Logger.LogWarning($"Could not delete {file}: {ex.Message}");
                }
            }
        }

        /// <summary>删掉插件根或内容根之下的一个目录；返回是否真的删了。删不掉只记警告。</summary>
        static bool DeleteOwnedDirectory(string dir)
        {
            if (!Directory.Exists(dir))
            {
                return false;
            }

            if (!ModLayout.IsUnder(dir, ModLayout.ModPluginsDir) && !ModLayout.IsUnder(dir, ModLayout.ContentDir))
            {
                ModPreloader.Logger.LogWarning($"Refusing to delete {dir}: it is not a mod package install directory.");
                return false;
            }

            try
            {
                DeleteTree(dir);
                return true;
            }
            catch (Exception ex)
            {
                ModPreloader.Logger.LogWarning($"Could not delete {dir}: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 递归删目录。联接和符号链接只删链接本身、不跟进去：不然会顺着链接把安装根以外的文件也删掉。
        /// 文件夹包复制过来的文件可能带只读属性，删文件前先去掉；链接文件不去，那样会改到链接指向的文件上。
        /// </summary>
        static void DeleteTree(string dir)
        {
            if (IsLink(dir))
            {
                Directory.Delete(dir, false);
                return;
            }

            foreach (string sub in Directory.GetDirectories(dir))
            {
                if (IsLink(sub))
                {
                    Directory.Delete(sub, false);
                }
                else
                {
                    DeleteTree(sub);
                }
            }

            foreach (string file in Directory.GetFiles(dir))
            {
                if (!IsLink(file))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }

                File.Delete(file);
            }

            Directory.Delete(dir, false);
        }

        /// <summary>是不是联接或符号链接（重解析点）；取属性失败（路径不存在等）时按不是处理。</summary>
        static bool IsLink(string path)
        {
            try
            {
                return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 模组包以外已经有的程序集：程序集名 → dll 路径，来自 BepInEx/core、游戏的 Managed、patchers 和 plugins（不含模组包的插件根），同名的先到先得。
        /// 包里有同名 dll 时不放进去，运行时用已有的那份；找入口类时基类链走到普通插件或库里，也从这里找到 dll 去解析。
        /// </summary>
        static Dictionary<string, string> ExternalAssemblies()
        {
            var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            void Add(string dir, SearchOption option)
            {
                if (!Directory.Exists(dir))
                {
                    return;
                }

                foreach (string file in Directory.GetFiles(dir, "*.dll", option))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    if (!ModLayout.IsUnder(file, ModLayout.ModPluginsDir) && !paths.ContainsKey(name))
                    {
                        paths[name] = file;
                    }
                }
            }

            Add(Paths.BepInExAssemblyDirectory, SearchOption.TopDirectoryOnly);
            Add(Paths.ManagedPath, SearchOption.TopDirectoryOnly);
            Add(Paths.PatcherPluginPath, SearchOption.AllDirectories);
            Add(Paths.PluginPath, SearchOption.AllDirectories);
            return paths;
        }

        /// <summary>游戏（Managed，含系统库）或 BepInEx/core 自带的程序集：它们不引用 CradleLoader，里面不可能有 CLMod 的子类。</summary>
        static bool IsGameOrBepInEx(Dictionary<string, string> external, string name)
            => external.TryGetValue(name, out string path)
               && (ModLayout.IsUnder(path, Paths.ManagedPath) || ModLayout.IsUnder(path, Paths.BepInExAssemblyDirectory));

        static ModsState ReadPrevious()
        {
            try
            {
                return ModStateFile.Read(ModLayout.StateFile);
            }
            catch (Exception ex)
            {
                ModPreloader.Logger.LogWarning($"Could not read {ModLayout.StateFile}, every mod package is installed again: {ex.Message}");
                return null;
            }
        }

        /// <summary>上次装好的包：Id → 产物清单。</summary>
        static Dictionary<string, ModInstallRecord> PreviousInstalls(ModsState previous)
        {
            var installs = new Dictionary<string, ModInstallRecord>(StringComparer.OrdinalIgnoreCase);
            if (previous == null)
            {
                return installs;
            }

            foreach (ModPackageRecord package in previous.Packages)
            {
                if (package.Id != null && package.Install != null && !installs.ContainsKey(package.Id))
                {
                    installs[package.Id] = package.Install;
                }
            }

            return installs;
        }

        /// <summary>
        /// 预加载器本身的指纹：程序集的 MVID（代码一变就变）、针对的游戏版本、BepInEx 版本。
        /// 和上次不同时所有包都重装，生成的插件跟着新的生成方式和新的 BepInEx 走。
        /// </summary>
        static string Fingerprint(string gameVersion)
            => $"{typeof(ModInstaller).Assembly.ManifestModule.ModuleVersionId:N}|{gameVersion}|{Paths.BepInExVersion}";

        static void WriteState(ModsState state)
        {
            try
            {
                ModStateFile.Write(ModLayout.StateFile, state);
            }
            catch (Exception ex)
            {
                ModPreloader.Logger.LogError($"Could not write {ModLayout.StateFile}: {ex}");
            }
        }

        /// <summary>装包出错：清单或包内容的问题只记一行；其它异常带上完整堆栈。</summary>
        static void Fail(ModPackageRecord package, Exception exception)
        {
            string file = Path.GetFileName(package.SourcePath);
            if (exception is ModPackageException)
            {
                package.Fail(ModRecordState.Failed, ModProblemKind.Install, exception.Message);
                ModPreloader.Logger.LogError($"Mod package '{file}' failed: {exception.Message}");
            }
            else
            {
                package.Fail(ModRecordState.Failed, ModProblemKind.Install, $"{exception.GetType().Name}: {exception.Message}");
                ModPreloader.Logger.LogError($"Mod package '{file}' failed:\n{exception}");
            }
        }

        static void LogSummary(List<ModPackageRecord> packages, List<ModPackageRecord> changed)
        {
            int installed = packages.Count(p => p.State == ModRecordState.Installed);
            int fresh = changed.Count(p => p.State == ModRecordState.Installed);
            int disabled = packages.Count(p => p.State == ModRecordState.Disabled);
            ModPreloader.Logger.LogMessage(
                $"Mod packages: {installed} ready ({fresh} installed or updated this time, {installed - fresh} unchanged), {disabled} disabled, {packages.Count - installed - disabled} failed.");

            foreach (ModPackageRecord package in packages.Where(p => p.State is ModRecordState.Invalid or ModRecordState.Failed))
            {
                ModPreloader.Logger.LogWarning($"Mod package '{Path.GetFileName(package.SourcePath)}' is {package.State}: {package.Problem}");
            }
        }

        static bool Is(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
