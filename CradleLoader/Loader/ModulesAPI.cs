using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.Mono.Bootstrap;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Loader
{
    /// <summary>对 BepInEx 已加载插件的只读视图，从 <see cref="CLAPI.Modules"/> 取；集中处理 <c>UnityChainloader.Instance</c> 可能未就绪的判空。</summary>
    public sealed class ModulesAPI
    {
        internal ModulesAPI() { }

        /// <summary>某个 BepInEx 插件是否已加载，用于软依赖判断；传的是插件 GUID，不是程序集名。</summary>
        public bool IsLoaded(string pluginGuid)
            => !string.IsNullOrEmpty(pluginGuid)
               && UnityChainloader.Instance?.Plugins.ContainsKey(pluginGuid) == true;

        /// <summary>BepInEx 已加载的全部插件。Chainloader 还没就绪时为空集合。</summary>
        public IEnumerable<PluginInfo> Plugins
            => UnityChainloader.Instance?.Plugins.Values ?? Enumerable.Empty<PluginInfo>();

        /// <summary>
        /// 已加载插件所在的程序集，加上已加载模组包 <c>Assemblies/</c> 里的全部程序集（去重，含 CradleLoader 自己）；
        /// 各类扫描器的默认作用域，见 <see cref="CradleLoader.Infra.TypesAPI.InPlugins"/>。
        /// </summary>
        public IEnumerable<Assembly> PluginAssemblies
            => Plugins.Select(p => p.Instance?.GetType().Assembly)
                      .Concat(ModPackageRegistry.Loaded.SelectMany(p => p.Assemblies))
                      .Where(a => a != null)
                      .Distinct();

        /// <summary>
        /// 本次启动在 <c>Mods/</c> 里扫描到的模组包，含禁用和没加载成功的（不支持当前游戏版本的、同 Id 里版本较旧的不在其中）。
        /// 扫描由预加载器在 BepInEx 加载插件之前完成，CradleLoader 的 Awake 之后即可用；BepInEx 加载完全部插件后各包的 <see cref="ModPackage.State"/> 才是最终结果。
        /// </summary>
        public IReadOnlyList<ModPackage> Packages => ModPackageRegistry.All;

        /// <summary>
        /// 模组的 Id：模组包用 Main.cminfo 里的 Id（打包后是 About.xml 的 Id），普通插件用插件 GUID；程序集不属于任何已加载插件时为 <c>null</c>。
        /// 拼存进存档或游戏数据的 key 要用这个，不能用 <see cref="ModNameOf"/>：名字是给玩家看的，可能是中文、可能改。
        /// </summary>
        internal static string ModIdOf(Assembly assembly)
        {
            string id = ModPackageRegistry.Of(assembly)?.Id;
            if (!string.IsNullOrEmpty(id))
            {
                return id;
            }

            foreach (PluginInfo plugin in CLAPI.Modules.Plugins)
            {
                if (plugin.Instance != null && plugin.Instance.GetType().Assembly == assembly)
                {
                    return string.IsNullOrEmpty(plugin.Metadata?.GUID) ? null : plugin.Metadata.GUID;
                }
            }

            return null;
        }

        /// <summary>给玩家看的模组名：模组包用包名，普通插件用插件名；程序集不属于任何已加载插件时为 <c>null</c>。</summary>
        internal static string ModNameOf(Assembly assembly)
        {
            string name = ModPackageRegistry.Of(assembly)?.Name;
            if (!string.IsNullOrEmpty(name))
            {
                return name;
            }

            foreach (PluginInfo plugin in CLAPI.Modules.Plugins)
            {
                if (plugin.Instance != null && plugin.Instance.GetType().Assembly == assembly)
                {
                    return string.IsNullOrEmpty(plugin.Metadata?.Name) ? null : plugin.Metadata.Name;
                }
            }

            return null;
        }
    }
}
