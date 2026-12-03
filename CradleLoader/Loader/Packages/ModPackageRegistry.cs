using System;
using System.Collections.Generic;
using System.Reflection;

namespace CradleLoader.Loader.Packages
{
    /// <summary>本次启动的全部模组包（来自预加载器写的状态文件），以及按 Id、程序集、文件路径反查所属的包。只在主线程读写。</summary>
    internal static class ModPackageRegistry
    {
        static List<ModPackage> all = [];
        static readonly Dictionary<string, ModPackage> byId = new(StringComparer.Ordinal);
        static readonly Dictionary<Assembly, ModPackage> byAssembly = [];
        static readonly List<ModPackage> loaded = [];

        /// <summary>本次启动的全部包，含禁用和有问题的；CradleLoader 的 Awake 读完状态文件后就有。</summary>
        internal static IReadOnlyList<ModPackage> All => all;

        /// <summary>已加载的包，按 BepInEx 的加载顺序。</summary>
        internal static IReadOnlyList<ModPackage> Loaded => loaded;

        /// <summary>登记全部包；Id 重复时只记第一个（预加载器已经保证同 Id 只留一个）。</summary>
        internal static void SetAll(List<ModPackage> packages)
        {
            all = packages ?? [];
            byId.Clear();
            foreach (ModPackage package in all)
            {
                if (package.Id != null && !byId.ContainsKey(package.Id))
                {
                    byId[package.Id] = package;
                }
            }
        }

        /// <summary>记下一个加载成功的包；须先填好 <see cref="ModPackage.Assemblies"/>，按加载顺序逐个调用。</summary>
        internal static void MarkLoaded(ModPackage package)
        {
            loaded.Add(package);
            foreach (Assembly assembly in package.Assemblies)
            {
                byAssembly[assembly] = package;
            }
        }

        internal static ModPackage Find(string id)
            => id != null && byId.TryGetValue(id, out ModPackage package) ? package : null;

        /// <summary>程序集所属的包：包里 Assemblies/ 的程序集，或为包生成的插件程序集（都在包的插件目录里）；都不是时为 null。包自己的 Awake 里就能查到。</summary>
        internal static ModPackage Of(Assembly assembly)
        {
            if (assembly == null)
            {
                return null;
            }
            if (byAssembly.TryGetValue(assembly, out ModPackage package))
            {
                return package;
            }
            string location;
            try
            {
                location = assembly.Location;
            }
            catch
            {
                // 动态程序集没有位置，读 Location 会抛。
                return null;
            }
            return OfLocation(location);
        }

        /// <summary>路径落在哪个包的插件目录里；不在任何包里时为 null。</summary>
        internal static ModPackage OfLocation(string path)
        {
            foreach (ModPackage package in all)
            {
                if (ModLayout.IsUnder(path, package.PluginDirectory))
                {
                    return package;
                }
            }
            return null;
        }
    }
}
