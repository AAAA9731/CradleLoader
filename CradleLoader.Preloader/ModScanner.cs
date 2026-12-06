using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Preloader
{
    /// <summary>扫描 <c>Mods/</c> 目录并读取各包的 About.xml；只读清单，不解包。</summary>
    internal static class ModScanner
    {
        /// <summary>
        /// 扫描 <c>Mods/</c> 顶层，返回要管的包（含禁用和清单有误的），按文件名排序。
        /// 声明的游戏版本不是 <paramref name="gameVersion"/> 的包直接当作不存在（不报、不列）；同 Id 的包只留版本最新的一个，其余当作不存在并记一条警告。
        /// 可以装的包 <see cref="ModPackageRecord.State"/> 为 <see cref="ModRecordState.Installed"/>（之后可能再被判失败）。
        /// </summary>
        internal static List<ModPackageRecord> Scan(string gameVersion)
        {
            List<ModPackageRecord> packages = ModFolder.ReadAll(ModLayout.ModsDir);
            packages.RemoveAll(p => ModFolder.IsForOtherGameVersion(p, gameVersion));
            return KeepNewestPerId(packages);
        }

        /// <summary>
        /// 同 Id（不区分大小写）的包只留版本号最大的一个，禁用的包也一起比；版本相同时留文件名排在前面的。
        /// 留下的那个是启用还是禁用，就是这个模组的状态。被比下去的从列表里去掉，记一条警告。
        /// </summary>
        static List<ModPackageRecord> KeepNewestPerId(List<ModPackageRecord> packages)
        {
            var dropped = new HashSet<ModPackageRecord>();
            foreach (IGrouping<string, ModPackageRecord> group in packages.Where(p => p.Id != null)
                         .GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            {
                ModPackageRecord newest = null;
                SemanticVersioning.Version newestVersion = null;
                foreach (ModPackageRecord package in group)
                {
                    SemanticVersioning.Version.TryParse(package.Version, out SemanticVersioning.Version version);
                    if (newest == null || (version != null && (newestVersion == null || version > newestVersion)))
                    {
                        newest = package;
                        newestVersion = version;
                    }
                }

                foreach (ModPackageRecord package in group.Where(p => p != newest))
                {
                    dropped.Add(package);
                }

                ModPreloader.Logger.LogWarning(
                    $"Several mod packages use the Id '{newest.Id}': {string.Join(", ", group.Select(p => $"{Path.GetFileName(p.SourcePath)} ({p.Version})"))}. " +
                    $"Using the newest, {Path.GetFileName(newest.SourcePath)}; the others are ignored.");
            }

            return dropped.Count == 0 ? packages : packages.Where(p => !dropped.Contains(p)).ToList();
        }
    }
}
