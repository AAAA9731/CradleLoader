using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CradleLoader.Map.Authoring;
using m2d;

namespace CradleLoader.Map.Internal
{
    /// <summary>
    /// 地图替换规则表。规则按登记顺序保存，已释放的规则保留在表里（调试页显示为 Disposed）。
    /// 只在主线程使用。
    /// </summary>
    internal static class MapReplaceRegistry
    {
        const string Tag = "[CradleLoader.Map]";

        static readonly List<MapReplacement> rules = new();

        /// <summary>
        /// 这个世界里每张图的本体实际用的是哪条规则（值为 null：原版，没有规则或编译失败退回了原版）。脚本跟着它走（findings L3 #5）：
        /// 本体退回原版时脚本也用原版，免得替换脚本去找不存在的标记点；本体读过之后规则再变，脚本也和本体一起等下次进世界再换。
        /// </summary>
        static readonly Dictionary<string, MapReplacement> applied = new(StringComparer.Ordinal);

        internal static void MarkApplied(string key, MapReplacement rule) => applied[key] = rule;

        /// <summary>读 key 的脚本时用哪条规则：本体读过就用本体实际用的那条，没读过（比如 @名字 内联别的图）就用当前胜出的。</summary>
        internal static MapReplacement ScriptRuleOf(string key) =>
            key != null && applied.TryGetValue(key, out MapReplacement rule) ? rule : WinnerOf(key);

        internal static MapReplacement[] Snapshot() => rules.ToArray();

        internal static MapReplacement Add(string key, CmapDocument document, int priority, Assembly caller)
        {
            MapRuntime.EnsureMainThread();
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (document == null) throw new ArgumentNullException(nameof(document));
            if (caller == null) throw new ArgumentNullException(nameof(caller));

            document.Validate();
            CmapDocument snapshot = CmapDocument.Parse(document.ToXml(), key + ".cmap");
            if (document.Key != key)
            {
                Plugin.Logger.LogInfo($"{Tag} Replacement document key '{document.Key}' is ignored; using '{key}'.");
            }
            snapshot.Key = key;
            snapshot.Validate();

            string owner = Loader.ModulesAPI.ModNameOf(caller) ?? caller.GetName().Name;
            var rule = new MapReplacement(key, owner, caller, priority, snapshot);
            rules.Add(rule);
            Plugin.Logger.LogInfo($"{Tag} Replacement for '{key}' registered by {owner} (priority {priority}).");
            OnChanged(key);
            return rule;
        }

        internal static void Dispose(MapReplacement rule)
        {
            if (rule.IsDisposed) return;
            MapRuntime.EnsureMainThread();
            rule.MarkDisposed();
            rule.CachedBody = null;
            rule.CachedFor = null;
            Plugin.Logger.LogInfo($"{Tag} Replacement for '{rule.Key}' by {rule.Owner} is disposed.");
            OnChanged(rule.Key);
        }

        /// <summary>key 上胜出的规则：未释放里 Priority 最大的，同级取后登记的。没有时返回 <c>null</c>。</summary>
        internal static MapReplacement WinnerOf(string key)
        {
            if (key == null) return null;
            MapReplacement winner = null;
            foreach (MapReplacement rule in rules)
            {
                if (rule.IsDisposed || !string.Equals(rule.Key, key, StringComparison.Ordinal)) continue;
                if (winner == null || rule.Priority >= winner.Priority) winner = rule;
            }
            return winner;
        }

        /// <summary>
        /// 返回胜出规则的地图字节（TMAP）。同一个 m2d 上只编译一次；编译失败时抛出异常，由调用方记录。
        /// 连接图里从本图出发的门会先写入 goto/jump_at、模组图片先登记，与 <see cref="MapRuntime"/> 的安装一致。
        /// </summary>
        internal static byte[] BodyOf(MapReplacement rule, M2DBase m2d)
        {
            if (rule.CachedBody != null && ReferenceEquals(rule.CachedFor, m2d)) return rule.CachedBody;

            CmapDocument copy = CmapDocument.Parse(rule.Document.ToXml(), rule.Key + ".cmap");
            MapRegistry.Connections.ApplyDoors(copy);
            MapCustomImages.Apply(m2d, copy, rule.OwnerAssembly);
            MapDraft draft = CmapCompiler.Compile(copy);
            byte[] body = TmapWriter.Build(draft, m2d);

            rule.CachedBody = body;
            rule.CachedFor = m2d;
            return body;
        }

        /// <summary>
        /// 世界已加载、而这张图这次已经读过本体时，变化要到下次进世界（读档，或回标题再进）才生效。
        /// 不在世界里换掉地图对象：原版大地图（WholeMapItem）持有 Map2d 引用，换掉对象后出口会指向已关闭的旧对象。
        /// 本体还没读过的图（包括世界加载前登记的情况）第一次打开时就读到新规则。
        /// </summary>
        static void OnChanged(string key)
        {
            LogConflicts(key);

            M2DBase m2d = M2DBase.Instance;
            if (m2d == null) return;
            Map2d target = m2d.getMapObject().Get(key);
            if (target == null || !target.prepared) return;
            Plugin.Logger.LogInfo($"{Tag} Replacement for '{key}' changed after this world already read the map; it takes effect when the world is loaded again (load a save, or return to the title and continue).");
        }

        static void LogConflicts(string key)
        {
            MapReplacement[] live = rules.Where(r => !r.IsDisposed && string.Equals(r.Key, key, StringComparison.Ordinal)).ToArray();
            if (live.Length < 2) return;

            MapReplacement winner = WinnerOf(key);
            string list = string.Join(", ", live.Select(r => r.Owner + " (priority " + r.Priority + ")"));
            Plugin.Logger.LogWarning($"{Tag} {live.Length} replacements for '{key}': {list}. {winner.Owner} wins.");
        }

        /// <summary>世界卸载：编好的本体是按这个世界的 M2DBase 编的，丢掉缓存，免得旧世界一直被引用。</summary>
        internal static void OnWorldDestructing()
        {
            applied.Clear();
            foreach (MapReplacement rule in rules)
            {
                rule.CachedBody = null;
                rule.CachedFor = null;
            }
        }
    }
}
