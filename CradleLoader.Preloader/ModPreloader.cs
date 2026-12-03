using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Preloader.Core.Patching;

namespace CradleLoader.Preloader
{
    /// <summary>
    /// BepInEx 预加载器补丁的入口。它不改任何程序集，只借 <see cref="BasePatcher.Initialize"/> 这个时机——
    /// 在 BepInEx 扫描 plugins 目录之前——整理模组包（见 <see cref="ModInstaller"/>）。
    /// 这之后 BepInEx 像对待普通插件一样加载为模组包生成的插件。
    /// </summary>
    [PatcherPluginInfo(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public sealed class ModPreloader : BasePatcher
    {
        const string MetadataKey = "AicGameVersion";

        internal static ManualLogSource Logger { get; private set; }

        public override void Initialize()
        {
            Logger = Log;
            try
            {
                ModInstaller.Run(BuiltFor(), RunningGameVersion());
            }
            catch (Exception ex)
            {
                // 整理失败时 plugins 里还是上次的产物，BepInEx 照样加载它们；CradleLoader 本体发现状态文件不是这次写的会提示。
                Log.LogError($"Mod packages could not be prepared: {ex}");
            }
        }

        /// <summary>编译时针对的游戏版本（程序集元数据 AicGameVersion），如 <c>0.30i</c>；读不到时为 null。</summary>
        static string BuiltFor()
        {
            foreach (AssemblyMetadataAttribute attribute in typeof(ModPreloader).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            {
                if (attribute.Key == MetadataKey)
                {
                    return string.IsNullOrEmpty(attribute.Value) ? null : attribute.Value;
                }
            }

            return null;
        }

        /// <summary>
        /// 正在运行的游戏版本：预加载阶段还不能问 Unity，和构建脚本一样从 <c>globalgamemanagers</c> 里找第一个版本号。读不到时为 null。
        /// </summary>
        static string RunningGameVersion()
        {
            try
            {
                string file = Path.Combine(Paths.GameDataPath, "globalgamemanagers");
                if (!File.Exists(file))
                {
                    return null;
                }

                // 二进制文件按单字节逐个转成字符（相当于 Latin-1），不依赖运行时有哪些编码表。
                byte[] bytes = File.ReadAllBytes(file);
                var chars = new char[bytes.Length];
                for (int i = 0; i < bytes.Length; i++)
                {
                    chars[i] = (char)bytes[i];
                }

                Match match = Regex.Match(new string(chars), @"0\.\d{2}[a-z]?\d*");
                return match.Success ? match.Value : null;
            }
            catch (Exception ex)
            {
                Logger.LogWarning($"Could not read the game version: {ex.Message}");
                return null;
            }
        }
    }
}
