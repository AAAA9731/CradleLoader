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
    /// Preload-phase sorting: scans <c>Mods/</c>, finds dependency cycles, uses MD5 to decide which packages need (re)installing, installs packages, deletes output no longer needed, and writes the state file.
    /// Installing a package = its dlls and the generated plugin dll go into <c>plugins/CradleLoader.Mods/&lt;Id&gt;/</c>,
    /// <c>Res/</c> goes into <c>content/Res/&lt;Id&gt;/</c>, and <c>Data/&lt;module&gt;/</c> goes into <c>content/&lt;module&gt;/&lt;Id&gt;/</c>.
    /// </summary>
    internal static class ModInstaller
    {
        const string AssembliesFolder = "Assemblies";
        const string ResFolder = "Res";
        const string DataFolder = "Data";

        /// <summary>Runs one pass. <paramref name="gameVersion"/> is the game version the preloader was compiled for; <paramref name="runningVersion"/> is the version read from the game files (null if unreadable).</summary>
        internal static void Run(string gameVersion, string runningVersion)
        {
            ModsState previous = ReadPrevious();
            var state = new ModsState
            {
                Loader = Fingerprint(gameVersion),
                GameVersion = gameVersion,
                ProcessId = Process.GetCurrentProcess().Id,
            };

            // Ordinary BepInEx plugins: first apply the enable/disable requests from the mod manager (renames), then scan and write the results to the state file. Must run before the plugins assemblies are listed below.
            state.Plugins.AddRange(PluginScanner.Run(ModLayout.PluginsDir, ModLayout.PluginTogglesFile, ModLayout.ModPluginsDir,
                new[] { Paths.BepInExAssemblyDirectory, Paths.ManagedPath }, message => ModPreloader.Logger.LogWarning(message)));

            Dictionary<string, ModInstallRecord> previousInstalls = PreviousInstalls(previous);
            bool sameLoader = previous != null && previous.Loader == state.Loader;

            // Wrong version installed: CradleLoader itself will not start this time, so no mod package is installed and everything from last time is removed.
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

            // First find unchanged packages: they reuse last time's output and claim their assembly names.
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

            // Assemblies an unchanged package gave up to another package must be reinstalled if nobody provides them now.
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

            // Remove first: delete last time's output for packages not installed this time and packages being reinstalled.
            var kept = new HashSet<string>(candidates.Where(p => p.Install != null && !changed.Contains(p)).Select(p => p.Id), StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, ModInstallRecord> old in previousInstalls)
            {
                if (!kept.Contains(old.Key))
                {
                    RemoveArtifacts(old.Key, old.Value);
                }
            }

            // Then install in dependency order: dependencies are installed first so later packages can resolve their assemblies when looking for entry classes.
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

        /// <summary>Fails every package on a dependency cycle: none of them can install, and keeping them would break BepInEx's dependency sorting.</summary>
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

        /// <summary>Fully installs one package: plugin folder, each module's content folder, the generated plugin. Throws on error; the caller cleans up.</summary>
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
                        // Not a managed assembly (native library etc.): copied as is, excluded from the entry class search and name clash checks.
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

                // Debug symbols, XML docs, etc. follow the dll with the same name: if the dll was not copied, neither are they.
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

                // A base class could not be resolved (usually a mod package dependency not yet installed), so entry classes may be missing: skip the hash so the mismatch reinstalls and searches again next launch.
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

        /// <summary>All of last time's output still exists (the player has not deleted any by hand).</summary>
        static bool IsIntact(ModInstallRecord install)
            => install.Files.All(f => File.Exists(ModLayout.FromStatePath(f)));

        /// <summary>Deletes a package's output folders. Only folders under the plugin root and content root are deleted, so a corrupted state file cannot delete anything elsewhere. <paramref name="quiet"/> is for cleaning up a half-installed package and logs nothing extra.</summary>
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

        /// <summary>Before installing, clears folders that may be left under this Id (e.g. the last pass was interrupted).</summary>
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

        /// <summary>The plugin root and content root belong to the preloader: folders and files not belonging to a package installed this time are deleted.</summary>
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

            // Do not enumerate when the root itself is a junction or symlink: it points at a folder elsewhere that CradleLoader did not create.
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

        /// <summary>Deletes one folder under the plugin root or content root; returns whether it was actually deleted. Failure only logs a warning.</summary>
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
        /// Deletes a folder recursively. Junctions and symlinks are removed as links without following them; otherwise files outside the install root would be deleted through the link.
        /// Files copied from folder packages may be read-only, so the attribute is cleared before deleting; not for link files, since that would change the link target.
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

        /// <summary>Whether this is a junction or symlink (reparse point); false when the attributes cannot be read (path missing etc.).</summary>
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
        /// Assemblies that already exist outside mod packages: assembly name → dll path, from BepInEx/core, the game's Managed, patchers and plugins (excluding the mod package plugin root); first one wins on name clashes.
        /// A package dll with the same name is not copied, and the existing one is used at runtime; when the entry class search reaches an ordinary plugin or library in the base class chain, its dll is also found here for resolution.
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

        /// <summary>Assemblies of the game (Managed, including system libraries) or BepInEx/core: they do not reference CradleLoader, so they cannot contain CLMod subclasses.</summary>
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

        /// <summary>Packages installed last time: Id → output list.</summary>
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
        /// Fingerprint of the preloader itself: the assembly MVID (changes with any code change), the target game version, the BepInEx version.
        /// When it differs from last time, all packages are reinstalled so generated plugins follow the new generation code and the new BepInEx.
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

        /// <summary>Package install error: manifest or package content problems log one line; other exceptions include the full stack trace.</summary>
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
