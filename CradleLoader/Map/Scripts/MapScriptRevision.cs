#nullable enable
using System.Runtime.CompilerServices;
using HarmonyLib;
using m2d;

namespace CradleLoader.Map.Scripts
{
    /// <summary>
    /// 地图事件脚本的修订号（findings L3 #4）。原版 <c>Map2d.open</c> 只在 <c>EVC == null</c> 时读脚本，<c>close()</c> 不清 <c>EVC</c>，
    /// 所以进过一次的地图再进时用的还是上次解析好的事件：之后才登记的 C# 地图事件、换掉的替换脚本都不生效。
    /// 登记表一变就加一；每张地图记下自己的脚本是在哪个修订号下读的，下次打开时修订号变了就让原版重读。当前这次进图期间不受影响。
    /// </summary>
    internal static class MapScriptRevision
    {
        static int current;

        static readonly ConditionalWeakTable<Map2d, StrongBox<int>> builtAt = new();

        /// <summary>C# 地图事件或地图替换规则有增删时调用。不分地图：变化很少，多重读几张图也只是和第一次进图一样多解析一遍。</summary>
        internal static void Bump() => current++;

        /// <summary>原版为这张地图读（或重读）脚本时调用。</summary>
        internal static void MarkBuilt(Map2d map)
        {
            builtAt.Remove(map);
            builtAt.Add(map, new StrongBox<int>(current));
        }

        /// <summary>这张地图手上的脚本是不是在登记表变化之前读的。没记过的（不是从原版读脚本的入口来的）不算，不去动它。</summary>
        internal static bool IsStale(Map2d map) => builtAt.TryGetValue(map, out StrongBox<int> revision) && revision.Value != current;
    }

    /// <summary>打开地图前，脚本过期就把 <c>EVC</c> 清掉，让原版按"第一次进图"重读（原版在非游戏模式下自己也会把 <c>EVC</c> 置空）。</summary>
    [HarmonyPatch(typeof(Map2d), nameof(Map2d.open))]
    internal static class Patch_Map2d_open_MapScriptRevision
    {
        static readonly AccessTools.FieldRef<Map2d, M2EventContainer> Evc = AccessTools.FieldRefAccess<Map2d, M2EventContainer>("EVC");

        [HarmonyPrefix]
        static void Prefix(Map2d __instance)
        {
            if (Evc(__instance) != null && MapScriptRevision.IsStale(__instance))
            {
                Evc(__instance) = null!;
            }
        }
    }
}
