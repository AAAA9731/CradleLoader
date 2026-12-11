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
    /// CradleLoader-side flow for mod packages. Packages are installed by the preloader (CradleLoader.Preloader) before BepInEx scans plugins,
    /// and BepInEx loads them as plain plugins in dependency order; generated plugins all depend on CradleLoader, so CradleLoader's Awake always runs first. This does only three things:
    /// in Awake, reads the state file to build the package list (so a mod's own Awake can find its package); records each package as BepInEx loads it; after everything has loaded, reconciles and finds reasons for packages that did not load.
    /// </summary>
    internal static class ModPackageLoader
    {
        /// <summary>Guards the two tables below: AssemblyResolve may fire on another thread.</summary>
        static readonly object sync = new();

        /// <summary>Assembly simple name → owning package and its DLL path in the plugin folder.</summary>
        static readonly Dictionary<string, (ModPackage Package, string Path)> filesByName = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Full path → loaded assembly; each file is LoadFrom'd only once.</summary>
        static readonly Dictionary<string, Assembly> assembliesByPath = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Called by Plugin.Awake after the version check passes: reads the state file to build the package list and subscribes to BepInEx's plugin-loaded event.</summary>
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

        /// <summary>Called by Plugin.Start after the modules initialize: tells each package's entry class that data is ready.</summary>
        internal static void NotifyDataLoaded()
        {
            foreach (ModPackage package in ModPackageRegistry.Loaded)
            {
                if (package.Plugin?.Instance is CLMod mod)
                {
                    // On error the report names which package's OnDataLoaded failed.
                    CLAPI.Errors.Guard(
                        mod.InvokeDataLoaded,
                        $"running OnDataLoaded of mod package {package.Id}");
                }
            }
        }

        /// <summary>
        /// Reads the state file written by the preloader. No file means the preloader is not installed; a file not written by this process means the preloader did not run this time.
        /// Both cases log an error (listed by the title-screen error notice); in the latter the list is still built from the old state, since the output in plugins was installed then.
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
                // CradleLoader itself thinks the version matches (or it would not get here), yet the preloader decided it does not and installed no package: the two read different versions, so the player must be told.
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
                package.InstallFingerprint = record.Install?.Hash;
                package.AssemblyFiles = record.Install?.Assemblies.Select(a => Path.Combine(dir, a)).ToList() ?? [];
            }

            return package;
        }

        /// <summary>Registers the assembly files in each package's plugin folder for AssemblyResolve. The preloader already guarantees no name clashes between packages.</summary>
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
        /// Called by BepInEx after each plugin loads (its Awake has already run). For plugins generated from mod packages, marks the package loaded and loads the package's other assemblies.
        /// Must not throw: BepInEx would count that as the plugin failing to load.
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

        /// <summary>Main thread: finds the reasons for packages the preloader installed but BepInEx did not load.</summary>
        static void Reconcile()
        {
            Dictionary<string, PluginInfo> plugins = UnityChainloader.Instance.Plugins;

            // Mark all as NotLoaded first, then find reasons (the dependency check needs each package's final state).
            List<ModPackage> notLoaded = ModPackageRegistry.All.Where(p => p.State == ModPackageState.Pending).ToList();
            foreach (ModPackage package in notLoaded)
            {
                if (package.Plugin != null)
                {
                    // The package's own plugin loaded and only registering assemblies failed afterwards: not an Id clash (the same-Id entry in the plugin table is the package itself).
                    package.State = ModPackageState.Failed;
                    SetProblem(package, ModProblemKind.Install, null,
                        "The mod package's plugin was loaded, but registering its assemblies failed; see the log for details.");
                }
                else if (plugins.TryGetValue(package.Id, out PluginInfo other))
                {
                    // A plain plugin with the same GUID has a higher version, and BepInEx loaded it instead of this package.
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
        /// Loads the assemblies in the package's plugin folder (sorted by file name). The one with the entry class was loaded with the plugin; this loads the rest for the modules to scan.
        /// Only packages BepInEx actually loaded get here; code of packages that did not load never enters the process.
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
                    // Skip only this file; the other assemblies load as usual.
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

        /// <summary>Loads an assembly by full path, each file only once.</summary>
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

        /// <summary>When BepInEx did not load a package, finds the most likely reason from its dependencies, as one sentence.</summary>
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

        /// <summary>Whether a plugin version satisfies a range. A malformed range counts as satisfied, so diagnostics never throw.</summary>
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
        /// Finds assemblies of other packages that a package's assemblies depend on; returns null when not found. May be called on any thread.
        /// Searches only installed packages not marked failed (BepInEx's own resolver runs first and usually finds it already).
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
