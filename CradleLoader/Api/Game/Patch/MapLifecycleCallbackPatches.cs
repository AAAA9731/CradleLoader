using System;
using HarmonyLib;
using m2d;
using nel;
using UnityEngine;
using CradleLoader.API;

namespace CradleLoader.API.Patch
{
    /// <summary>
    /// 世界卸载（回标题等）：玩家包装器不随换图作废，这里是它在"新游戏/读档"之外的另一个失效时机，
    /// 不依赖 PR 恰好被 Unity 销毁。
    /// </summary>
    [HarmonyPatch(typeof(NelM2DBase), nameof(NelM2DBase.destruct), new[] { typeof(bool) })]
    internal static class Patch_NelM2DBase_destruct_Players
    {
        [HarmonyPrefix]
        static void Prefix() => GamePlayer.InvalidateAllPlayers();
    }

    /// <summary>
    /// 地图以 NORMAL 模式打开只发生在 <c>M2DBase.changeMap</c> 里、紧跟在 <c>curMap = newM</c> 之后，
    /// 其它模式（子地图、全图预览、编辑器）不是当前地图，不算。
    /// </summary>
    [HarmonyPatch(typeof(Map2d), nameof(Map2d.open), new[] { typeof(GameObject), typeof(MAPMODE), typeof(M2SubMap) })]
    internal static class Patch_Map2d_open_Lifecycle
    {
        [HarmonyPostfix]
        static void Postfix(Map2d __instance, MAPMODE _mode)
        {
            if (_mode == MAPMODE.NORMAL)
            {
                GameMapLifecycle.Opened(__instance);
            }
        }
    }

    /// <summary>
    /// 每一次关图（切图、读档、回标题、子地图回收）都走这个无参重载，当前地图在这里被置成 <c>null</c>。
    /// 前缀记下关之前它是不是当前地图；<c>ALay == null</c> 时原版直接返回，什么都没关，后缀据 <c>mode</c> 跳过。
    /// </summary>
    [HarmonyPatch(typeof(Map2d), nameof(Map2d.close), new Type[0])]
    internal static class Patch_Map2d_close_Lifecycle
    {
        [HarmonyPrefix]
        static void Prefix(Map2d __instance, out bool __state) => __state = GameMapLifecycle.IsCurrent(__instance);

        [HarmonyPostfix]
        static void Postfix(Map2d __instance, bool __state)
        {
            if (__instance.mode == MAPMODE.CLOSED)
            {
                GameMapLifecycle.Closed(__instance, __state);
            }
        }
    }

    /// <summary>只有 NORMAL 模式（当前地图）的 <c>initAction</c> 会走到这里；<c>NelM2DBase</c> 的覆写不调 base，所以补覆写。</summary>
    [HarmonyPatch(typeof(NelM2DBase), nameof(NelM2DBase.mapActionInitted), new[] { typeof(Map2d) })]
    internal static class Patch_NelM2DBase_mapActionInitted_Lifecycle
    {
        [HarmonyPostfix]
        static void Postfix(Map2d Mp) => GameMapLifecycle.ActionInitialized(Mp);
    }

    /// <summary>只有 NORMAL 模式（当前地图）的 <c>closeAction</c> 会走到这里，关图时先于 <c>Map2d.close</c> 收尾。</summary>
    [HarmonyPatch(typeof(NelM2DBase), nameof(NelM2DBase.mapActionClosed), new[] { typeof(Map2d) })]
    internal static class Patch_NelM2DBase_mapActionClosed_Lifecycle
    {
        [HarmonyPostfix]
        static void Postfix(Map2d Mp) => GameMapLifecycle.ActionClosed(Mp);
    }
}
