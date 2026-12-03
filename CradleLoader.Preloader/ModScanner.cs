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
            var packages = new List<ModPackageRecord>();
            string dir = ModLayout.ModsDir;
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
                    : fileName.EndsWith(ModLayout.CmodSuffix, StringComparison.OrdinalIgnoreCase)
                      || fileName.EndsWith(ModLayout.CmodSuffix + ModLayout.DisabledSuffix, StringComparison.OrdinalIgnoreCase);
                if (isPackage)
                {
                    packages.Add(ReadPackage(path, isFolder));
                }
            }

            packages = packages.OrderBy(p => Path.GetFileName(p.SourcePath), StringComparer.OrdinalIgnoreCase).ToList();
            packages.RemoveAll(p => IsForOtherGameVersion(p, gameVersion));
            return KeepNewestPerId(packages);
        }

        /// <summary>
        /// 读一个包的清单：禁用的为 Disabled（清单有误时原因照样记下，模组管理器里能看到，但不算加载失败），
        /// 启用的清单读不出或有误为 Invalid，其余为 Installed（游戏版本和同 Id 之后再筛）。
        /// </summary>
        static ModPackageRecord ReadPackage(string path, bool isFolder)
        {
            string fileName = Path.GetFileName(path);
            var package = new ModPackageRecord
            {
                SourcePath = path,
                IsFolder = isFolder,
                Enabled = !fileName.EndsWith(ModLayout.DisabledSuffix, StringComparison.OrdinalIgnoreCase),
                Name = ModLayout.DisplayNameOf(fileName),
            };

            try
            {
                ModManifest.Load(package);
                package.State = package.Enabled ? ModRecordState.Installed : ModRecordState.Disabled;
            }
            catch (Exception ex)
            {
                // 只影响这一个包；ModPackageException 的消息本身就是给玩家看的。包本身不是合法 zip 的，归到"解包出错"。
                // 玩家已经禁用的包不算失败，否则标题画面每次启动都会弹加载失败告知。
                ModProblemKind kind = ex.InnerException is InvalidDataException ? ModProblemKind.Install : ModProblemKind.Manifest;
                package.Fail(package.Enabled ? ModRecordState.Invalid : ModRecordState.Disabled, kind,
                    ex is ModPackageException ? ex.Message : "About/About.xml: " + ex.Message);
            }

            return package;
        }

        /// <summary>清单读出来了、声明的游戏版本却不是当前版本：给别的游戏版本用的包，跟这份游戏无关。</summary>
        static bool IsForOtherGameVersion(ModPackageRecord package, string gameVersion)
            => package.Id != null && package.GameVersion != null && gameVersion != null
               && !string.Equals(package.GameVersion, gameVersion, StringComparison.OrdinalIgnoreCase);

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
