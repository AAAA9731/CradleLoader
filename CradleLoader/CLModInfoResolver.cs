using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Unity.Mono.Bootstrap;

namespace CradleLoader
{
    /// <summary>
    /// 按 dll 文件名检索 <see cref="CLModInfo"/>；信息来自已加载 BepInEx 插件上的
    /// <see cref="CLModInfoAttribute"/>（读不到时退化成 BepInPlugin 元数据/文件名），只对本次真正加载了的 dll 有效。
    /// 结果按已加载插件数缓存：插件数变了就重建；Chainloader 未就绪时不缓存。如需强制重新读取调用 <see cref="Invalidate"/>。
    /// </summary>
    internal static class CLModInfoResolver
    {
        static Dictionary<string, CLModInfo> byFileName;

        /// <summary>建缓存时 Chainloader 里的插件数；数量变了说明还有插件加载进来，需要重建。</summary>
        static int builtPluginCount;

        /// <summary>
        /// 查询 <paramref name="fileName"/>（如 "SomeMod.dll"，不含路径）对应的模组信息。
        /// 该 dll 没加载或没标特性时返回一条 <see cref="CLModInfo.HasModInfo"/> 为 false 的兜底记录，
        /// 不会返回 null，调用方可以直接展示 <see cref="CLModInfo.DisplayName"/>。
        /// </summary>
        internal static CLModInfo Resolve(string fileName)
        {
            Dictionary<string, CLModInfo> map = Index();

            return map.TryGetValue(fileName, out CLModInfo info)
                ? info
                : new CLModInfo
                {
                    FileName = fileName,
                    DisplayName = Path.GetFileNameWithoutExtension(fileName),
                };
        }

        /// <summary>丢弃缓存，下次 <see cref="Resolve"/> 时重新扫描已加载插件。</summary>
        internal static void Invalidate()
        {
            byFileName = null;
        }

        /// <summary>
        /// 取当前索引。Chainloader 还没就绪时返回空表且不缓存，否则会把"什么都没有"永久记下来；
        /// 已缓存但插件数变了则重建。
        /// </summary>
        static Dictionary<string, CLModInfo> Index()
        {
            UnityChainloader chainloader = UnityChainloader.Instance;
            if (chainloader == null)
            {
                return new Dictionary<string, CLModInfo>(StringComparer.OrdinalIgnoreCase);
            }

            int count = chainloader.Plugins.Count;
            if (byFileName == null || count != builtPluginCount)
            {
                byFileName = Build(chainloader);
                builtPluginCount = count;
            }

            return byFileName;
        }

        /// <summary>遍历 BepInEx 已加载的插件，按 dll 文件名建索引。</summary>
        static Dictionary<string, CLModInfo> Build(UnityChainloader chainloader)
        {
            var map = new Dictionary<string, CLModInfo>(StringComparer.OrdinalIgnoreCase);

            foreach (PluginInfo pluginInfo in chainloader.Plugins.Values)
            {
                string location = pluginInfo.Location;
                if (string.IsNullOrEmpty(location))
                {
                    continue;
                }

                string fileName = Path.GetFileName(location);
                CLModInfoAttribute attribute = FindAttribute(pluginInfo);

                // 一个 dll 里有多个插件类时，优先保留标了特性的那条。
                if (map.TryGetValue(fileName, out CLModInfo existing) && (existing.HasModInfo || attribute == null))
                {
                    continue;
                }

                map[fileName] = Compose(fileName, pluginInfo.Metadata, attribute);
            }

            return map;
        }

        /// <summary>先找插件主类上的特性，没有再找它所在程序集上的；插件实例缺失或反射失败都返回 null。</summary>
        static CLModInfoAttribute FindAttribute(PluginInfo pluginInfo)
        {
            Type type = pluginInfo.Instance?.GetType();
            if (type == null)
            {
                return null;
            }

            try
            {
                return (CLModInfoAttribute)Attribute.GetCustomAttribute(type, typeof(CLModInfoAttribute))
                    ?? (CLModInfoAttribute)Attribute.GetCustomAttribute(type.Assembly, typeof(CLModInfoAttribute));
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] Failed to read the CLModInfo of mod \"{pluginInfo.Metadata?.Name ?? type.FullName}\": {ex.Message}");
                return null;
            }
        }

        static CLModInfo Compose(string fileName, BepInPlugin metadata, CLModInfoAttribute attribute)
        {
            return new CLModInfo
            {
                FileName = fileName,
                DisplayName = Text(attribute?.DisplayName)
                    ?? Text(metadata?.Name)
                    ?? Path.GetFileNameWithoutExtension(fileName),
                Author = Text(attribute?.Author),
                Description = Text(attribute?.Description),
                Version = Text(attribute?.Version) ?? Text(metadata?.Version?.ToString()),
                Url = Text(attribute?.Url),
                HasModInfo = attribute != null,
            };
        }

        /// <summary>把空串/ 纯空白归一成 null，省得展示层到处判空白。</summary>
        static string Text(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
