using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CradleLoader.Loader.Packages;
using Mono.Cecil;

namespace CradleLoader.Preloader
{
    /// <summary>
    /// Enables/disables and scans ordinary BepInEx plugins before BepInEx loads plugins (called from <see cref="ModInstaller.Run"/>).
    /// First applies the enable/disable requests left by CradleLoader (<see cref="PluginToggleFile"/>: renaming between <c>X.dll</c> and <c>X.dll.disabled</c>),
    /// then scans the plugins folder and writes the results to the state file, which the mod manager uses to list plugins.
    /// </summary>
    internal static class PluginScanner
    {
        const string BepInPluginAttribute = "BepInEx.BepInPlugin";
        const string BepInDependencyAttribute = "BepInEx.BepInDependency";
        const string StringTypeName = "System.String";
        const string ObjectTypeName = "System.Object";

        /// <summary><c>BepInEx.DependencyFlags.SoftDependency</c>.</summary>
        const int SoftDependencyFlag = 2;

        /// <summary>Maximum depth when following the base class chain for dependencies, guarding against cycles or abnormally long inheritance chains in an assembly.</summary>
        const int MaxBaseDepth = 64;

        /// <summary>
        /// Applies the requests (deleting the request file afterwards), then scans <c>*.dll</c> and <c>*.dll.disabled</c> in all subfolders of <paramref name="pluginsDir"/>,
        /// skipping <paramref name="excludedDir"/> (plugins generated for mod packages) and CradleLoader itself (the dll with plugin GUID <see cref="ModLayout.LoaderGuid"/>).
        /// Does not throw: failures applying or reading go into the matching record's <see cref="PluginFileRecord.Problem"/>, everything else goes to <paramref name="log"/>.
        /// </summary>
        /// <param name="pluginsDir">BepInEx plugins folder (<c>BepInEx/plugins</c>).</param>
        /// <param name="requestFile">Enable/disable request file (<see cref="ModLayout.PluginTogglesFile"/>).</param>
        /// <param name="excludedDir">Folder not scanned (<see cref="ModLayout.ModPluginsDir"/>).</param>
        /// <param name="resolverDirectories">Folders Cecil searches for assemblies when reading enums in attribute arguments (BepInEx/core, the game's Managed).</param>
        /// <param name="log">Warning output.</param>
        /// <returns>Records of plugin dlls, sorted by relative path (case-insensitive).</returns>
        internal static List<PluginFileRecord> Run(string pluginsDir, string requestFile, string excludedDir,
            IEnumerable<string> resolverDirectories, Action<string> log)
        {
            var records = new List<PluginFileRecord>();
            try
            {
                Dictionary<string, string> problems = ApplyRequests(pluginsDir, requestFile, excludedDir, log);
                if (Directory.Exists(pluginsDir))
                {
                    Scan(pluginsDir, excludedDir, resolverDirectories, problems, log, records);
                }

                foreach (KeyValuePair<string, string> unmatched in problems)
                {
                    log($"No plugin file was found for the toggle request {unmatched.Key}: {unmatched.Value}");
                }
            }
            catch (Exception ex)
            {
                log($"Could not scan the BepInEx plugins: {ex.Message}");
            }

            records.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.RelativePath, b.RelativePath));
            return records;
        }

        /// <summary>
        /// Applies the enable/disable requests and deletes the request file. Failure reasons are returned by relative path and recorded on the matching records during the scan.
        /// </summary>
        static Dictionary<string, string> ApplyRequests(string pluginsDir, string requestFile, string excludedDir, Action<string> log)
        {
            var problems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, bool> requests;
            try
            {
                requests = PluginToggleFile.Read(requestFile);
            }
            catch (Exception ex)
            {
                log($"Could not read the plugin toggle requests {requestFile}: {ex.Message}");
                requests = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            }

            foreach (KeyValuePair<string, bool> request in requests)
            {
                string rel = request.Key;
                if (!IsValidRelativePath(rel))
                {
                    log($"Ignored the plugin toggle request with an invalid path: {rel}");
                    continue;
                }

                string enabledPath = Path.Combine(pluginsDir, rel.Replace('/', Path.DirectorySeparatorChar));
                string disabledPath = enabledPath + ModLayout.DisabledSuffix;
                if (ModLayout.IsUnder(enabledPath, excludedDir))
                {
                    log($"Ignored the plugin toggle request for {rel}: it belongs to a mod package.");
                    continue;
                }

                Toggle(rel, enabledPath, disabledPath, request.Value, problems, log);
            }

            if (File.Exists(requestFile))
            {
                try
                {
                    File.Delete(requestFile);
                }
                catch (Exception ex)
                {
                    log($"Could not delete the plugin toggle requests {requestFile}: {ex.Message}");
                }
            }

            return problems;
        }

        /// <summary>
        /// Renames <c>X.dll</c> (<paramref name="enabledPath"/>) and <c>X.dll.disabled</c> (<paramref name="disabledPath"/>) as requested.
        /// Does nothing when already in the requested state; when disabling with both files present, nothing is overwritten and the reason goes into <paramref name="problems"/>.
        /// </summary>
        static void Toggle(string rel, string enabledPath, string disabledPath, bool enabled,
            Dictionary<string, string> problems, Action<string> log)
        {
            try
            {
                if (enabled)
                {
                    if (!File.Exists(enabledPath))
                    {
                        if (File.Exists(disabledPath))
                        {
                            File.Move(disabledPath, enabledPath);
                        }
                        else
                        {
                            log($"Could not enable {rel}: the file was not found.");
                        }
                    }
                }
                else if (File.Exists(enabledPath))
                {
                    if (File.Exists(disabledPath))
                    {
                        problems[rel] = $"Could not disable it: {Path.GetFileName(disabledPath)} already exists.";
                    }
                    else
                    {
                        File.Move(enabledPath, disabledPath);
                    }
                }
                else if (!File.Exists(disabledPath))
                {
                    log($"Could not disable {rel}: the file was not found.");
                }
            }
            catch (Exception ex)
            {
                string verb = enabled ? "enable" : "disable";
                problems[rel] = $"Could not {verb} it: {ex.Message}";
                log($"Could not {verb} {rel}: {ex.Message}");
            }
        }

        /// <summary>Paths in requests must be relative <c>.dll</c> paths under the plugins folder and cannot escape it.</summary>
        static bool IsValidRelativePath(string rel)
        {
            if (string.IsNullOrEmpty(rel) || rel.IndexOf(':') >= 0 || rel[0] == '/' || rel[0] == '\\')
            {
                return false;
            }

            return rel.EndsWith(ModLayout.DllSuffix, StringComparison.OrdinalIgnoreCase)
                && !rel.Split('/', '\\').Any(segment => segment == "..");
        }

        static bool IsPluginFileName(string name)
            => name.EndsWith(ModLayout.DllSuffix, StringComparison.OrdinalIgnoreCase)
               || name.EndsWith(ModLayout.DllSuffix + ModLayout.DisabledSuffix, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Scans the plugins folder and records the dlls to list in <paramref name="records"/>; used <paramref name="problems"/> entries are removed.
        /// </summary>
        static void Scan(string pluginsDir, string excludedDir, IEnumerable<string> resolverDirectories,
            Dictionary<string, string> problems, Action<string> log, List<PluginFileRecord> records)
        {
            string root = Path.GetFullPath(pluginsDir).TrimEnd('\\', '/');
            List<string> files = Directory.GetFiles(pluginsDir, "*", SearchOption.AllDirectories)
                .Where(f => IsPluginFileName(Path.GetFileName(f)))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();

            using (var resolver = new DefaultAssemblyResolver())
            {
                foreach (string directory in resolverDirectories)
                {
                    if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
                    {
                        resolver.AddSearchDirectory(directory);
                    }
                }

                foreach (string file in files)
                {
                    if (ModLayout.IsUnder(file, excludedDir))
                    {
                        continue;
                    }

                    bool enabled = !file.EndsWith(ModLayout.DisabledSuffix, StringComparison.OrdinalIgnoreCase);
                    string enabledPath = enabled ? file : ModLayout.StripSuffix(file, ModLayout.DisabledSuffix);
                    if (!enabled && File.Exists(enabledPath))
                    {
                        log($"Skipped {Path.GetFileName(file)}: {Path.GetFileName(enabledPath)} exists as well.");
                        continue;
                    }

                    string rel = Path.GetFullPath(enabledPath).Substring(root.Length + 1).Replace('\\', '/');

                    List<PluginRecord> plugins;
                    string readProblem = null;
                    try
                    {
                        plugins = ReadPlugins(file, resolver);
                    }
                    catch (BadImageFormatException)
                    {
                        // Local non-.NET files are not plugins; disabled ones are still listed so the player can enable them again.
                        if (enabled)
                        {
                            continue;
                        }

                        plugins = new List<PluginRecord>();
                        readProblem = "Could not read the file: it is not a .NET assembly.";
                    }
                    catch (Exception ex)
                    {
                        if (enabled)
                        {
                            log($"Could not read the plugin {rel}, skipped it: {ex.Message}");
                            continue;
                        }

                        plugins = new List<PluginRecord>();
                        readProblem = "Could not read the plugin information: " + ex.Message;
                    }

                    // A dll without [BepInPlugin] is a library and is not listed.
                    if (readProblem == null && plugins.Count == 0)
                    {
                        continue;
                    }

                    // CradleLoader itself is not listed.
                    if (plugins.Any(p => string.Equals(p.Guid, ModLayout.LoaderGuid, StringComparison.Ordinal)))
                    {
                        continue;
                    }

                    var record = new PluginFileRecord { RelativePath = rel, Enabled = enabled, Problem = readProblem };
                    record.Plugins.AddRange(plugins);
                    if (problems.TryGetValue(rel, out string toggleProblem))
                    {
                        problems.Remove(rel);
                        record.Problem = record.Problem == null ? toggleProblem : record.Problem + " " + toggleProblem;
                    }

                    records.Add(record);
                }
            }
        }

        /// <summary>Reads <c>[BepInPlugin]</c> on the assembly's top-level types (nested types are ignored, as in BepInEx); returns an empty list when there is none.</summary>
        static List<PluginRecord> ReadPlugins(string file, IAssemblyResolver resolver)
        {
            var plugins = new List<PluginRecord>();
            var parameters = new ReaderParameters { AssemblyResolver = resolver, ReadSymbols = false, InMemory = true };
            using (AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(file, parameters))
            {
                foreach (TypeDefinition type in assembly.MainModule.Types)
                {
                    CustomAttribute pluginAttribute = type.CustomAttributes.FirstOrDefault(a => a.AttributeType.FullName == BepInPluginAttribute);
                    if (pluginAttribute != null)
                    {
                        plugins.Add(ReadPlugin(type, pluginAttribute));
                    }
                }
            }

            return plugins;
        }

        static PluginRecord ReadPlugin(TypeDefinition type, CustomAttribute pluginAttribute)
        {
            var plugin = new PluginRecord
            {
                Guid = Argument(pluginAttribute, 0),
                Name = Argument(pluginAttribute, 1),
                Version = Argument(pluginAttribute, 2),
            };

            foreach (CustomAttribute attribute in DependencyAttributes(type))
            {
                try
                {
                    plugin.Dependencies.Add(ReadDependency(attribute));
                }
                catch (Exception)
                {
                    // If this entry cannot be read, skip it; other dependencies are still recorded.
                }
            }

            return plugin;
        }

        /// <summary>
        /// <c>[BepInDependency]</c> declared on the type itself and its base class chain, matching BepInEx's rule (it collects with <c>inherit: true</c> along base classes up to <c>System.Object</c>):
        /// dependencies declared on a base class also apply to derived plugins.
        /// </summary>
        static IEnumerable<CustomAttribute> DependencyAttributes(TypeDefinition type)
        {
            TypeDefinition current = type;
            for (int depth = 0; current != null && depth < MaxBaseDepth; depth++)
            {
                foreach (CustomAttribute attribute in current.CustomAttributes)
                {
                    if (attribute.AttributeType.FullName == BepInDependencyAttribute)
                    {
                        yield return attribute;
                    }
                }

                current = BaseDefinition(current);
            }
        }

        /// <summary>Definition of the base class, up to <c>System.Object</c>. Returns null when the base class cannot be resolved (its assembly is missing or unreadable), so dependencies stop at this level.</summary>
        static TypeDefinition BaseDefinition(TypeDefinition type)
        {
            if (type.BaseType == null || type.BaseType.FullName == ObjectTypeName)
            {
                return null;
            }

            try
            {
                return type.BaseType.Resolve();
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// <c>[BepInDependency]</c>: argument 0 is the GUID; among the following arguments, strings are version ranges and others are <c>DependencyFlags</c> (checked for the soft dependency bit).
        /// The position of flags differs between constructor overloads, so no fixed index is used.
        /// </summary>
        static PluginDependencyRecord ReadDependency(CustomAttribute attribute)
        {
            var dependency = new PluginDependencyRecord { Guid = Argument(attribute, 0) };
            for (int i = 1; i < attribute.ConstructorArguments.Count; i++)
            {
                CustomAttributeArgument argument = attribute.ConstructorArguments[i];
                if (argument.Type.FullName == StringTypeName)
                {
                    dependency.VersionRange = argument.Value as string;
                }
                else
                {
                    dependency.Soft = (Convert.ToInt32(argument.Value) & SoftDependencyFlag) != 0;
                }
            }

            return dependency;
        }

        static string Argument(CustomAttribute attribute, int index)
            => attribute.ConstructorArguments.Count > index ? attribute.ConstructorArguments[index].Value as string : null;
    }
}
