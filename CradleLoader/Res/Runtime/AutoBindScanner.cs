using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace CradleLoader.Res.Runtime
{
    /// <summary>
    /// At startup, scans plugin assemblies for static classes marked with <see cref="CLResourceFolderAttribute"/>: mounts the folder given by the class attribute and fills the static fields marked with <see cref="CLResourceAttribute"/>.
    /// Classes without the class attribute only get a warning; no default folder is guessed. <c>ModResources.MountDefault()</c>/<c>BindStaticFields(Type)</c> bind manually.
    /// </summary>
    internal static class AutoBindScanner
    {
        internal static void ScanAll()
        {
            int totalFolders = 0;
            int totalFields = 0;

            // PluginAssemblies is already deduplicated (one assembly may back several plugin instances).
            foreach (Assembly assembly in CLAPI.Modules.PluginAssemblies)
            {
                try
                {
                    (int folders, int fields) = ScanAssembly(assembly);
                    totalFolders += folders;
                    totalFields += fields;
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, $"auto-scanning resources of assembly {assembly.GetName().Name}");
                }
            }

            Plugin.Logger.LogMessage(
                $"[CradleLoader.Res] Automatic resource discovery finished: found {totalFolders} resource folders, bound {totalFields} resource fields.");
        }

        /// <returns>(number of distinct folders mounted, number of fields bound), for this assembly only.</returns>
        private static (int Folders, int Fields) ScanAssembly(Assembly assembly)
        {
            // Assemblies in a mod package are relative to the package's Res/; plain BepInEx plugins are relative to the dll's folder.
            string dllDirectory = Path.GetDirectoryName(assembly.Location);
            string baseDirectory = Loader.Packages.ModPackageRegistry.Of(assembly)?.ResDirectory
                                   ?? (string.IsNullOrEmpty(dllDirectory) ? "." : dllDirectory);
            string modId = assembly.GetName().Name;

            HashSet<string> mountedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int fieldsBound = 0;

            foreach (Type type in CLAPI.Types.Of(assembly))
            {
                CLResourceFolderAttribute folderAttr = type.GetCustomAttribute<CLResourceFolderAttribute>();

                if (folderAttr == null)
                {
                    WarnIfOrphaned(type);
                    continue;
                }

                string absoluteFolder;
                try
                {
                    absoluteFolder = Path.GetFullPath(Path.Combine(baseDirectory, folderAttr.Folder ?? string.Empty));
                }
                catch (Exception ex)
                {
                    Errors.ErrorLog.ReportContent(Loader.ModulesAPI.ModNameOf(assembly) ?? assembly.GetName().Name,
                        $"[CradleLoader.Res] The [CLResourceFolder(\"{folderAttr.Folder}\")] path on {type.FullName} is invalid: {ex.Message}");
                    continue;
                }

                // Each [CLResourceFolder] class gets its own mount table (keyed by the type's full name),
                // so same-named relative paths in different classes do not hit the same cache entry in a shared ModResources.
                ModResources classResources = CLAPI.Res.For(modId + "#" + type.FullName);
                classResources.Mount(absoluteFolder);
                mountedFolders.Add(absoluteFolder);
                fieldsBound += classResources.BindStaticFields(type);
            }

            if (mountedFolders.Count > 0)
            {
                Plugin.Logger.LogInfo(
                    $"[CradleLoader.Res] {modId}: found {mountedFolders.Count} resource folders, bound {fieldsBound} resource fields.");
            }

            return (mountedFolders.Count, fieldsBound);
        }

        /// <summary>Warns when a class has <see cref="CLResourceAttribute"/> fields but no <see cref="CLResourceFolderAttribute"/>.</summary>
        private static void WarnIfOrphaned(Type type)
        {
            int orphanCount = 0;
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            {
                if (Attribute.IsDefined(field, typeof(CLResourceAttribute)))
                {
                    orphanCount++;
                }
            }

            if (orphanCount > 0)
            {
                Plugin.Logger.LogWarning(
                    $"[CradleLoader.Res] {type.FullName} has {orphanCount} [CLResource] fields but the class is missing " +
                    "[CLResourceFolder]; auto-binding skipped.");
            }
        }
    }
}
