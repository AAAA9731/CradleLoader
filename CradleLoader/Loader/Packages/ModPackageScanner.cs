using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CradleLoader.Infra;

namespace CradleLoader.Loader.Packages
{
    /// <summary>扫描 <c>Mods/</c> 目录并读取各包的 About.xml；切换启停。</summary>
    internal static class ModPackageScanner
    {
        const string CmodSuffix = ".cmod";
        const string DisabledSuffix = ".disabled";

        /// <summary>
        /// 扫描 <c>Mods/</c> 顶层，返回全部包（含禁用和有问题的），按文件名排序。
        /// 读 About.xml，检查 Id 重复和游戏版本；可以加载的包 <see cref="ModPackage.State"/> 为 <see cref="ModPackageState.Pending"/>。不解包。
        /// </summary>
        internal static List<ModPackage> Scan()
        {
            var packages = new List<ModPackage>();
            string dir = CLAPI.Paths.ModsDir;
            if (!Directory.Exists(dir))
            {
                return packages;
            }

            foreach (string path in Directory.GetFileSystemEntries(dir))
            {
                string fileName = Path.GetFileName(path);
                bool isFolder = Directory.Exists(path);
                bool isPackage = isFolder
                    ? !fileName.StartsWith(".", StringComparison.Ordinal)
                    : fileName.EndsWith(CmodSuffix, StringComparison.OrdinalIgnoreCase)
                      || fileName.EndsWith(CmodSuffix + DisabledSuffix, StringComparison.OrdinalIgnoreCase);
                if (isPackage)
                {
                    packages.Add(ReadPackage(path, isFolder));
                }
            }

            packages = packages.OrderBy(p => Path.GetFileName(p.SourcePath), StringComparer.OrdinalIgnoreCase).ToList();
            MarkDuplicateIds(packages);
            foreach (ModPackage package in packages.Where(p => p.State == ModPackageState.Pending))
            {
                CheckGameVersion(package);
            }

            return packages;
        }

        /// <summary>改名切换启停（加上或去掉 <c>.disabled</c>），下次启动生效。失败时返回 false 并给出原因，不抛异常。</summary>
        internal static bool SetEnabled(ModPackage package, bool enabled, out string error)
        {
            if (package.Enabled == enabled)
            {
                error = null;
                return true;
            }

            string from = package.SourcePath;
            string to = enabled ? StripSuffix(from, DisabledSuffix) : from + DisabledSuffix;
            if (File.Exists(to) || Directory.Exists(to))
            {
                error = $"\"{Path.GetFileName(to)}\" already exists.";
                return false;
            }

            try
            {
                if (package.IsFolder)
                {
                    Directory.Move(from, to);
                }
                else
                {
                    File.Move(from, to);
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Plugin.Logger.LogWarning($"[CradleLoader] Failed to toggle mod package \"{Path.GetFileName(from)}\": {ex.Message}");
                return false;
            }

            package.SourcePath = to;
            package.Enabled = enabled;
            error = null;
            return true;
        }

        /// <summary>读一个包的清单：清单读不出或有误为 Invalid，禁用为 Disabled，其余为 Pending（重复和游戏版本之后再查）。</summary>
        static ModPackage ReadPackage(string path, bool isFolder)
        {
            string fileName = Path.GetFileName(path);
            var package = new ModPackage
            {
                SourcePath = path,
                IsFolder = isFolder,
                Enabled = !fileName.EndsWith(DisabledSuffix, StringComparison.OrdinalIgnoreCase),
                Name = StripSuffix(StripSuffix(fileName, DisabledSuffix), CmodSuffix),
            };

            try
            {
                ModManifest.Load(package);
                package.State = package.Enabled ? ModPackageState.Pending : ModPackageState.Disabled;
            }
            catch (Exception ex)
            {
                // 只影响这一个包；ModPackageException 的消息本身就是给玩家看的。
                package.State = ModPackageState.Invalid;
                package.Problem = ex is ModPackageException ? ex.Message : "About/About.xml: " + ex.Message;
            }

            return package;
        }

        /// <summary>已启用且清单有效的包里 Id 重复的，全部标为 Invalid。</summary>
        static void MarkDuplicateIds(List<ModPackage> packages)
        {
            List<ModPackage> candidates = packages.Where(p => p.State == ModPackageState.Pending).ToList();
            foreach (IGrouping<string, ModPackage> group in candidates.GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            {
                foreach (ModPackage package in group)
                {
                    string others = string.Join(", ", group.Where(p => p != package).Select(p => Path.GetFileName(p.SourcePath)));
                    package.State = ModPackageState.Invalid;
                    package.Problem = $"Duplicate Id '{package.Id}' (also used by {others}).";
                }
            }
        }

        /// <summary>清单声明了支持的游戏版本、但不包括当前版本的，标为 Unsupported。</summary>
        static void CheckGameVersion(ModPackage package)
        {
            string current = GameVersionGuard.Current;
            if (package.GameVersions.Count == 0 || current == null || package.GameVersions.Contains(current))
            {
                return;
            }

            package.State = ModPackageState.Unsupported;
            package.Problem = $"Supports game version(s) {string.Join(", ", package.GameVersions)}, not {current}.";
        }

        static string StripSuffix(string text, string suffix)
            => text.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? text.Substring(0, text.Length - suffix.Length) : text;
    }
}
