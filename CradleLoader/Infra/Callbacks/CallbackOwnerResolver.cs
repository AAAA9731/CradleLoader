using System.Collections.Generic;
using System.Reflection;
using BepInEx;

namespace CradleLoader.Infra
{
    /// <summary>把订阅者所在的程序集映射回 BepInEx 插件 GUID，用于回调诊断里的责任人字段。</summary>
    internal static class CallbackOwnerResolver
    {
        // 每次派发都要查一次，所以按程序集缓存；只在主线程的派发泵里调用。
        static readonly Dictionary<Assembly, string> cache = new();

        internal static string ResolveGuid(Assembly assembly)
        {
            if (assembly == null)
            {
                return "unknown";
            }

            if (!cache.TryGetValue(assembly, out string guid))
            {
                guid = Lookup(assembly);
                cache[assembly] = guid;
            }

            return guid;
        }

        static string Lookup(Assembly assembly)
        {
            foreach (PluginInfo plugin in CLAPI.Modules.Plugins)
            {
                if (plugin.Instance != null && plugin.Instance.GetType().Assembly == assembly)
                {
                    return plugin.Metadata.GUID;
                }
            }

            // 映射不到任何已加载插件（例如订阅者是 CradleLoader 组件自己），保留程序集名。
            return assembly.GetName().Name;
        }
    }
}
