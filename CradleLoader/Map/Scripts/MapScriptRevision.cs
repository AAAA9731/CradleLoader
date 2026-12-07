#nullable enable
using System.Runtime.CompilerServices;
using HarmonyLib;
using m2d;

namespace CradleLoader.Map.Scripts
{
    /// <summary>
    /// Revision number of map event scripts (findings L3 #4). Vanilla <c>Map2d.open</c> reads the script only when <c>EVC == null</c>, and <c>close()</c> does not clear <c>EVC</c>,
    /// so re-entering a map uses the events parsed last time: C# map events registered later and swapped replacement scripts would not take effect.
    /// Incremented whenever the registries change; each map records the revision its script was read at, and when the revision has changed on the next open, vanilla is made to reread it. The current map stay is unaffected.
    /// </summary>
    internal static class MapScriptRevision
    {
        static int current;

        static readonly ConditionalWeakTable<Map2d, StrongBox<int>> builtAt = new();

        /// <summary>Called when C# map events or map replacement rules are added or removed. Not per map: changes are rare, and rereading a few extra maps only costs as much parsing as a first entry.</summary>
        internal static void Bump() => current++;

        /// <summary>Called when vanilla reads (or rereads) the script for this map.</summary>
        internal static void MarkBuilt(Map2d map)
        {
            builtAt.Remove(map);
            builtAt.Add(map, new StrongBox<int>(current));
        }

        /// <summary>Whether this map's script was read before the registries changed. Maps never recorded (not coming from the vanilla script-reading entry) do not count and are left alone.</summary>
        internal static bool IsStale(Map2d map) => builtAt.TryGetValue(map, out StrongBox<int> revision) && revision.Value != current;
    }

    /// <summary>Before opening a map, clears <c>EVC</c> if the script is stale, so vanilla rereads it as on a first entry (vanilla itself also nulls <c>EVC</c> outside game mode).</summary>
    [HarmonyPatch(typeof(Map2d), nameof(Map2d.open))]
    internal static class Patch_Map2d_open_MapScriptRevision
    {
        [HarmonyPrefix]
        static void Prefix(Map2d __instance)
        {
            if (__instance.EVC != null && MapScriptRevision.IsStale(__instance))
            {
                __instance.EVC = null!;
            }
        }
    }
}
