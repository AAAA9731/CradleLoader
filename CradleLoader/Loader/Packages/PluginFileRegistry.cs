using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Unity.Mono.Bootstrap;

namespace CradleLoader.Loader.Packages
{
    /// <summary>
    /// 本次启动的普通 BepInEx 插件 dll（预加载器扫描后写进状态文件的 <see cref="ModsState.Plugins"/>），以及玩家在模组管理页提的启停请求。
    /// 插件 dll 游戏运行时已经加载、改不了名，启停写进 <see cref="PluginToggleFile"/>，预加载器下次启动时执行。
    /// </summary>
    internal static class PluginFileRegistry
    {
        static List<PluginFile> all = new();

        /// <summary>插件 dll，按相对路径排序。没有状态文件时为空。</summary>
        internal static IReadOnlyList<PluginFile> All => all;

        /// <summary>
        /// 由 <see cref="ModPackageLoader.Install"/> 调用：按状态文件建列表；顺带读还没执行的请求（预加载器这次没跑时会留下），页面上照样显示"重启后启用/禁用"。
        /// </summary>
        internal static void Load(ModsState state)
        {
            all = state?.Plugins.Where(p => !string.IsNullOrEmpty(p.RelativePath)).Select(p => new PluginFile(p)).ToList() ?? new List<PluginFile>();

            Dictionary<string, bool> requests;
            try
            {
                requests = PluginToggleFile.Read(ModLayout.PluginTogglesFile);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] Could not read {ModLayout.PluginTogglesFile}: {ex.Message}");
                return;
            }

            foreach (PluginFile file in all)
            {
                if (requests.TryGetValue(file.RelativePath, out bool enabled) && enabled != file.EnabledAtLaunch)
                {
                    file.Requested = enabled;
                }
            }
        }

        /// <summary>
        /// 把 <paramref name="changes"/>（插件 dll → 要不要启用）并进已有的请求，整个写进请求文件；成功后各项的 <see cref="PluginFile.Requested"/> 跟着更新。
        /// 改回本次启动时状态的，从请求里去掉。写不进去时返回 false，<paramref name="error"/> 是原因，各项保持原样。
        /// </summary>
        internal static bool Request(IReadOnlyDictionary<PluginFile, bool> changes, out string error)
        {
            var next = new Dictionary<PluginFile, bool?>();
            var requests = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (PluginFile file in all)
            {
                bool target = changes.TryGetValue(file, out bool changed) ? changed : file.EnabledNext;
                next[file] = target == file.EnabledAtLaunch ? null : target;
                if (target != file.EnabledAtLaunch)
                {
                    requests[file.RelativePath] = target;
                }
            }

            try
            {
                PluginToggleFile.Write(ModLayout.PluginTogglesFile, requests);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }

            foreach (KeyValuePair<PluginFile, bool?> item in next)
            {
                item.Key.Requested = item.Value;
            }

            error = null;
            return true;
        }

        /// <summary>
        /// 这一行 dll 这次是否已经由 BepInEx 加载（BepInEx 加载完之后问才准）。光看 GUID 不够：同一个 GUID 的新旧两份 dll 只会加载其中一个，
        /// 两行都说"已加载"就误导了，所以还要看加载来源是不是这一行的 dll。
        /// </summary>
        internal static bool IsLoaded(string guid, string relativePath)
        {
            return guid != null
                   && UnityChainloader.Instance?.Plugins is { } plugins
                   && plugins.TryGetValue(guid, out PluginInfo info)
                   && info.Instance != null
                   && IsFrom(info, relativePath);
        }

        /// <summary>插件是不是从 <paramref name="relativePath"/> 这个 dll 加载的（路径不分大小写）。<c>Location</c> 为空或路径解析失败时当作不是。</summary>
        static bool IsFrom(PluginInfo info, string relativePath)
        {
            if (string.IsNullOrEmpty(info.Location))
            {
                return false;
            }

            try
            {
                string expected = Path.GetFullPath(Path.Combine(BepInEx.Paths.PluginPath, relativePath.Replace('/', Path.DirectorySeparatorChar)));
                return string.Equals(Path.GetFullPath(info.Location), expected, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 硬依赖 <paramref name="file"/> 里任一插件的：别的插件 dll 里的插件和模组包（About.xml 的依赖就是 BepInEx 依赖），显示名去重。
        /// 只看下次启动还启用的，给"禁用后它们也不会加载"的提示用。
        /// </summary>
        internal static List<string> DependentsOf(PluginFile file)
        {
            var guids = new HashSet<string>(file.Plugins.Select(p => p.Guid).Where(g => g != null), StringComparer.OrdinalIgnoreCase);
            var names = new List<string>();
            foreach (PluginFile other in all)
            {
                if (other == file || !other.EnabledNext)
                {
                    continue;
                }

                foreach (PluginRecord plugin in other.Plugins)
                {
                    if (plugin.Dependencies.Any(d => !d.Soft && d.Guid != null && guids.Contains(d.Guid)))
                    {
                        names.Add(plugin.Name ?? plugin.Guid ?? other.FileName);
                    }
                }
            }

            foreach (ModPackage package in ModPackageRegistry.All)
            {
                if (package.Enabled && package.Dependencies.Any(d => d.Id != null && guids.Contains(d.Id)))
                {
                    names.Add(package.Name ?? package.Id);
                }
            }

            return names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    /// <summary>模组管理页里的一个 BepInEx 插件 dll：整个 dll 一起启用或禁用。</summary>
    internal sealed class PluginFile
    {
        internal PluginFile(PluginFileRecord record)
        {
            RelativePath = record.RelativePath;
            EnabledAtLaunch = record.Enabled;
            Plugins = record.Plugins.ToList();
            Problem = record.Problem;
        }

        /// <summary>相对 <c>BepInEx/plugins/</c> 的路径（<c>/</c> 分隔），按启用时的文件名记（不带 <c>.disabled</c>）。</summary>
        internal string RelativePath { get; }

        /// <summary>文件名（不带目录和 <c>.disabled</c>）。</summary>
        internal string FileName => RelativePath.Substring(RelativePath.LastIndexOf('/') + 1);

        /// <summary>本次启动时是否启用（文件是 <c>.dll</c> 还是 <c>.dll.disabled</c>）。</summary>
        internal bool EnabledAtLaunch { get; }

        /// <summary>已经写进请求文件、下次启动要变成的状态；没有请求时为 null。</summary>
        internal bool? Requested { get; set; }

        /// <summary>下次启动后的状态：有请求按请求，否则同本次启动。</summary>
        internal bool EnabledNext => Requested ?? EnabledAtLaunch;

        /// <summary>dll 里的插件（<c>[BepInPlugin]</c>）。</summary>
        internal IReadOnlyList<PluginRecord> Plugins { get; }

        /// <summary>预加载器读不出 dll、或者执行启停请求失败的原因（英文整句）；没有时为 null。</summary>
        internal string Problem { get; }

        /// <summary>显示名：各插件的 Name 用" / "连起来；一个都没有时用文件名。</summary>
        internal string DisplayName
        {
            get
            {
                List<string> names = Plugins.Select(p => p.Name ?? p.Guid).Where(n => !string.IsNullOrEmpty(n)).ToList();
                return names.Count == 0 ? FileName : string.Join(" / ", names);
            }
        }
    }
}
