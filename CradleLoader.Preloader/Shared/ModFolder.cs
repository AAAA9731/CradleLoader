using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CradleLoader.Loader.Packages
{
    /// <summary>
    /// 列出 <c>Mods/</c> 顶层的包并读各自的 About.xml，不解包、不筛选。预加载器的 <c>ModScanner</c> 在此基础上按游戏版本和同 Id 筛，
    /// 游戏内从 zip 安装时用它找同 Id 的旧包。预加载器与 CradleLoader 本体共用这一份源文件。
    /// </summary>
    internal static class ModFolder
    {
        /// <summary>
        /// <paramref name="modsDir"/> 顶层的全部包（含禁用的和清单有误的），按文件名排序；目录不存在时返回空表。
        /// 包是：不以 <c>.</c> 开头的文件夹（可以带 <c>.disabled</c> 后缀）、<c>*.cmod</c>、<c>*.cmod.disabled</c>。
        /// </summary>
        internal static List<ModPackageRecord> ReadAll(string modsDir)
        {
            var packages = new List<ModPackageRecord>();
            if (!Directory.Exists(modsDir))
            {
                return packages;
            }

            foreach (string path in Directory.GetFileSystemEntries(modsDir))
            {
                bool isFolder = Directory.Exists(path);
                if (IsPackage(Path.GetFileName(path), isFolder))
                {
                    packages.Add(ReadPackage(path, isFolder));
                }
            }

            return packages.OrderBy(p => Path.GetFileName(p.SourcePath), StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary><c>Mods/</c> 顶层的这一项是不是包。</summary>
        internal static bool IsPackage(string fileName, bool isFolder)
        {
            return isFolder
                ? !fileName.StartsWith(".", StringComparison.Ordinal)
                : fileName.EndsWith(ModLayout.CmodSuffix, StringComparison.OrdinalIgnoreCase)
                  || fileName.EndsWith(ModLayout.CmodSuffix + ModLayout.DisabledSuffix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>清单读出来了、声明的游戏版本却不是 <paramref name="gameVersion"/>：给别的游戏版本用的包。没写 GameVersion 的包哪个版本都算。</summary>
        internal static bool IsForOtherGameVersion(ModPackageRecord package, string gameVersion)
            => package.Id != null && package.GameVersion != null && gameVersion != null
               && !string.Equals(package.GameVersion, gameVersion, StringComparison.OrdinalIgnoreCase);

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
    }
}
