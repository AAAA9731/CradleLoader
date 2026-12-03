using System;
using System.IO;
using BepInEx;

namespace CradleLoader.Loader.Packages
{
    /// <summary>
    /// 模组包相关的目录约定。预加载器与 CradleLoader 本体共用这一份源文件（两边各编一次），
    /// 只依赖 BepInEx 的 <see cref="Paths"/>：预加载阶段它已经设置好。
    /// </summary>
    internal static class ModLayout
    {
        /// <summary>CradleLoader 本体的 BepInEx 插件 GUID；为模组包生成的插件都硬依赖它。</summary>
        internal const string LoaderGuid = "CradleLoader";

        internal const string CmodSuffix = ".cmod";
        internal const string DisabledSuffix = ".disabled";

        /// <summary>素材模块名：包里的 <c>Res/</c> 装到 <c>content/Res/&lt;Id&gt;/</c>。</summary>
        internal const string ResModule = "Res";

        /// <summary>模组包目录：<c>游戏目录/Mods/</c>。</summary>
        internal static string ModsDir => Path.Combine(Paths.GameRootPath, "Mods");

        /// <summary>CradleLoader 的运行期产出与状态目录：<c>BepInEx/CradleLoader/</c>。</summary>
        internal static string StateDir => Path.Combine(Paths.BepInExRootPath, "CradleLoader");

        /// <summary>预加载器写、CradleLoader 读的状态文件：<c>BepInEx/CradleLoader/mods-state.xml</c>。</summary>
        internal static string StateFile => Path.Combine(StateDir, "mods-state.xml");

        /// <summary>各模块的模组内容根：<c>BepInEx/CradleLoader/content/</c>，下面是 <c>&lt;模块名&gt;/&lt;模组 Id&gt;/</c>。</summary>
        internal static string ContentDir => Path.Combine(StateDir, "content");

        /// <summary>为模组包生成的 BepInEx 插件的根：<c>BepInEx/plugins/CradleLoader.Mods/</c>，每个包一个以 Id 命名的子目录。</summary>
        internal static string ModPluginsDir => Path.Combine(Paths.PluginPath, "CradleLoader.Mods");

        /// <summary>旧版本的解包缓存 <c>BepInEx/CradleLoader/cmod/</c>；现在不用了，预加载器见到就删。</summary>
        internal static string LegacyCacheDir => Path.Combine(StateDir, "cmod");

        /// <summary>某个包的插件目录：包里的 dll 与生成的插件 dll。</summary>
        internal static string PluginDirectoryOf(string id) => Path.Combine(ModPluginsDir, id);

        /// <summary>某个包给某个模块的内容目录：<c>content/&lt;模块名&gt;/&lt;Id&gt;/</c>。</summary>
        internal static string ContentDirectoryOf(string module, string id) => Path.Combine(ContentDir, module, id);

        /// <summary>生成的插件程序集名（也是文件名，不含扩展名）。</summary>
        internal static string PluginAssemblyNameOf(string id) => "cmod." + id;

        /// <summary>
        /// <paramref name="path"/> 是否在 <paramref name="directory"/> 之下（不含目录本身），不区分大小写（Windows 文件系统）。路径非法时返回 false。
        /// </summary>
        internal static bool IsUnder(string path, string directory)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(directory))
            {
                return false;
            }

            try
            {
                string root = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                return Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>相对 BepInEx 根目录的路径（<c>/</c> 分隔），状态文件里记产物用；不在 BepInEx 目录下时原样返回完整路径。</summary>
        internal static string ToStatePath(string path)
        {
            string full = Path.GetFullPath(path);
            return IsUnder(full, Paths.BepInExRootPath)
                ? full.Substring(Path.GetFullPath(Paths.BepInExRootPath).TrimEnd(Path.DirectorySeparatorChar).Length + 1).Replace(Path.DirectorySeparatorChar, '/')
                : full;
        }

        /// <summary><see cref="ToStatePath"/> 的逆运算。</summary>
        internal static string FromStatePath(string path)
            => Path.IsPathRooted(path) ? path : Path.Combine(Paths.BepInExRootPath, path.Replace('/', Path.DirectorySeparatorChar));

        /// <summary>去掉文件名末尾的 <c>.disabled</c> 与 <c>.cmod</c>，作为清单读不出时的显示名。</summary>
        internal static string DisplayNameOf(string fileName) => StripSuffix(StripSuffix(fileName, DisabledSuffix), CmodSuffix);

        internal static string StripSuffix(string text, string suffix)
            => text.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? text.Substring(0, text.Length - suffix.Length) : text;
    }
}
