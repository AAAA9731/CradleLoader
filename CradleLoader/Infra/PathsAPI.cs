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

        /// <summary>CradleLoader 自己的安装目录：<c>plugins/CradleLoader/</c>。</summary>
        public string CLRoot => Path.Combine(Paths.PluginPath, "CradleLoader");

        /// <summary>设置项配置文件目录：<c>BepInEx/config/CradleLoader/</c>；放在 config 下因为它是用户数据，与 plugins 互不波及。</summary>
        public string ConfigDir => Path.Combine(Paths.ConfigPath, "CradleLoader");

        /// <summary>CradleLoader 的运行期产出与状态目录：<c>BepInEx/CradleLoader/</c>；独立于 plugins（会被整包替换）和 config（会被单独备份）之外。</summary>
        public string StateDir => ModLayout.StateDir;

        /// <summary>模组包目录：<c>游戏目录/Mods/</c>，放 <c>.cmod</c> 文件或同结构的文件夹。</summary>
        public string ModsDir => ModLayout.ModsDir;

        /// <summary>
        /// 为模组包生成的插件的根：<c>BepInEx/plugins/CradleLoader.Mods/</c>，每个包一个以 Id 命名的子目录（包里的 dll 和生成的插件 dll）。
        /// 由预加载器管理，启动时不属于已装模组包的内容会被删掉，不要往里放别的东西。
        /// </summary>
        public string ModPluginsDir => ModLayout.ModPluginsDir;

        /// <summary>
        /// 模组包内容的根：<c>BepInEx/CradleLoader/content/</c>，下面是 <c>&lt;模块名&gt;/&lt;模组 Id&gt;/</c>（如 <c>Res/someone.hatmod/</c>）。
        /// 由预加载器管理，同样不要往里放别的东西；整个删掉也没关系，下次启动会重新装出来。
        /// </summary>
        public string ContentDir => ModLayout.ContentDir;

        /// <summary>
        /// 某个模组的默认资源根。模组包里的程序集是包的素材目录 <c>content/Res/&lt;Id&gt;/</c>（即包里的 <c>Res/</c>）；
        /// 普通 BepInEx 插件是 dll 所在目录下、与 dll 同名（不含扩展名）的子文件夹，例如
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

        /// <summary>
        /// <paramref name="path"/> 是否在 <paramref name="directory"/> 之下（不含目录本身），不区分大小写（Windows 文件系统）。
        /// 路径非法时返回 false。核心里判断"文件属于哪个目录/包"一律走这里。
        /// </summary>
        internal static bool IsUnder(string path, string directory) => ModLayout.IsUnder(path, directory);

        /// <summary>幂等创建各目录；由 <see cref="Plugin"/> 在 Awake 阶段尽早调用一次。</summary>
        internal void EnsureDirectories()
        {
            Directory.CreateDirectory(ConfigDir);
            Directory.CreateDirectory(StateDir);
            Directory.CreateDirectory(ModsDir);
        }
    }
}
