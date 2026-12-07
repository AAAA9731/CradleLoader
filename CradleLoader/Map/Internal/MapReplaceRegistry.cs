using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CradleLoader.Map.Authoring;
using m2d;

namespace CradleLoader.Map.Internal
{
    /// <summary>
    /// Table of map replacement rules. Rules are kept in registration order; released rules stay in the table (shown as Disposed on the debug page).
    /// Main thread only.
    /// </summary>
    internal static class MapReplaceRegistry
    {
        const string Tag = "[CradleLoader.Map]";

        static readonly List<MapReplacement> rules = new();

        /// <summary>
        /// Which rule each map's body actually used in this world (null value: vanilla, either no rule or a compile failure fell back to vanilla). The script follows it (findings L3 #5):
        /// when the body fell back to vanilla the script is vanilla too, so a replacement script does not look for markers that do not exist; if the rule changes after the body was read, the script changes together with the body on the next world entry.
        /// </summary>
        static readonly Dictionary<string, MapReplacement> applied = new(StringComparer.Ordinal);

        internal static void MarkApplied(string key, MapReplacement rule) => applied[key] = rule;

        /// <summary>Rule used when reading the script of key: if the body was read, the rule the body actually used; if not (e.g. @name inlining another map), the current winner.</summary>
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

        /// <summary>Winning rule on key: the unreleased one with the highest Priority, the later registration on ties. <c>null</c> when none.</summary>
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
        /// Returns the map bytes (TMAP) of the winning rule. Compiled only once per m2d; throws on compile failure, and the caller records it.
        /// Door links starting from this map in the connection graph get goto/jump_at written first and mod images registered first, consistent with installation in <see cref="MapRuntime"/>.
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
        /// When the world is loaded and this map's body has already been read this time, changes take effect on the next world entry (loading a save, or returning to the title and coming back).
        /// The map object is not replaced inside the world: the vanilla big map (WholeMapItem) holds Map2d references, and after replacing the object exits would point to the closed old object.
        /// Maps whose body has not been read yet (including rules registered before the world loads) read the new rule when first opened.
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

        /// <summary>World unload: compiled bodies were compiled against this world's M2DBase, so the cache is dropped to avoid keeping the old world referenced.</summary>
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
