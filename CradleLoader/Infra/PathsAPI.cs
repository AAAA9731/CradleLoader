using System;
using System.IO;
using System.Reflection;
using BepInEx;
using CradleLoader.Loader;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Infra
{
    /// <summary>CradleLoader 约定的目录结构，从 <see cref="CLAPI.Paths"/> 取；公开给模组作者，避免各自重新拼路径。</summary>
    public sealed class PathsAPI
    {
        internal PathsAPI() { }

        /// <summary>BepInEx 的 plugins 目录。</summary>
        public string PluginsRoot => Paths.PluginPath;

        /// <summary>CradleLoader 系列自己的根目录：<c>plugins/CradleLoader/</c>。</summary>
        public string CLRoot => Path.Combine(PluginsRoot, "CradleLoader");

        /// <summary>CradleLoader 随包分发的第三方依赖目录：<c>plugins/CradleLoader/libs/</c>。</summary>
        public string LibsDir => Path.Combine(CLRoot, "libs");

        /// <summary>设置项配置文件目录：<c>BepInEx/config/CradleLoader/</c>；放在 config 下因为它是用户数据，与 plugins 互不波及。</summary>
        public string ConfigDir => Path.Combine(Paths.ConfigPath, "CradleLoader");

        /// <summary>CradleLoader 的运行期产出与状态目录：<c>BepInEx/CradleLoader/</c>；独立于 plugins（会被整包替换）和 config（会被单独备份）之外。</summary>
        public string StateDir => Path.Combine(Paths.BepInExRootPath, "CradleLoader");

        /// <summary>模组包目录：<c>游戏目录/Mods/</c>，放 <c>.cmod</c> 文件或同结构的文件夹。</summary>
        public string ModsDir => Path.Combine(Paths.GameRootPath, "Mods");

        /// <summary>模组包的解包缓存：<c>BepInEx/CradleLoader/cmod/</c>，每个包一个以 Id 命名的子目录；整个删掉也没关系，下次启动重新解出。</summary>
        public string PackageCacheDir => Path.Combine(StateDir, "cmod");

        /// <summary>
        /// 某个模组的默认资源根。模组包里的程序集是包的 <c>Res/</c>；普通 BepInEx 插件是 dll 所在目录下、与 dll 同名（不含扩展名）的子文件夹，例如
        /// <c>plugins/WNMN/WeNeedMoreNoels.dll</c> → <c>plugins/WNMN/WeNeedMoreNoels/</c>。
        /// </summary>
        public string DefaultResRootOf(Assembly assembly)
        {
            if (assembly == null)
            {
                throw new ArgumentNullException(nameof(assembly));
            }

            ModPackage package = ModPackageRegistry.Of(assembly);
            if (package?.ResDirectory != null)
            {
                return package.ResDirectory;
            }

            string location = assembly.Location;
            string directory = Path.GetDirectoryName(location);
            string name = Path.GetFileNameWithoutExtension(location);
            return Path.Combine(string.IsNullOrEmpty(directory) ? "." : directory, name);
        }

        /// <summary>幂等创建各目录；由 <see cref="Plugin"/> 在 Awake 阶段尽早调用一次。</summary>
        internal void EnsureDirectories()
        {
            Directory.CreateDirectory(LibsDir);
            Directory.CreateDirectory(ConfigDir);
            Directory.CreateDirectory(StateDir);
            Directory.CreateDirectory(ModsDir);
        }
    }
}
