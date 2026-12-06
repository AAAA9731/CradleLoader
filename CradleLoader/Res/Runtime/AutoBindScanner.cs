using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace CradleLoader.Res.Runtime
{
    /// <summary>
    /// 启动时扫描插件程序集里标了 <see cref="CLResourceFolderAttribute"/> 的 static 类：挂载类特性指定的文件夹，回填标了 <see cref="CLResourceAttribute"/> 的静态字段。
    /// 没标类特性的类只记警告，不猜默认文件夹；也可以用 <c>ModResources.MountDefault()</c>/<c>BindStaticFields(Type)</c> 手动绑定。
    /// </summary>
    internal static class AutoBindScanner
    {
        internal static void ScanAll()
        {
            int totalFolders = 0;
            int totalFields = 0;

            // PluginAssemblies 已做去重（同一程序集可能对应多个插件实例）。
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

        /// <returns>(挂载的不同文件夹数, 成功绑定的字段数)，只统计这个程序集。</returns>
        private static (int Folders, int Fields) ScanAssembly(Assembly assembly)
        {
            // 模组包里的程序集相对包的 Res/；普通 BepInEx 插件相对 dll 所在目录。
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

                // 每个打了 [CLResourceFolder] 的类各用独立挂载表（按类型全限定名区分），
                // 避免不同类的同名相对路径撞上共享 ModResources 里的同一缓存条目。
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

        /// <summary>类里有 <see cref="CLResourceAttribute"/> 字段但没打 <see cref="CLResourceFolderAttribute"/> 时提示一下。</summary>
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
