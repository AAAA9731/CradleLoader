using System;
using HarmonyLib;
using m2d;
using nel;
using UnityEngine;
using CradleLoader.API;

namespace CradleLoader.API.Patch
{
    /// <summary>
    /// A map opens in NORMAL mode only in <c>M2DBase.changeMap</c>, right after <c>curMap = newM</c>;
    /// other modes (submaps, full map preview, editor) are not the current map and do not count.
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
    /// Every map close (map change, load, back to title, submap reclaim) goes through this parameterless overload, where the current map is set to <c>null</c>.
    /// Closing a non-current map such as a submap also publishes <c>MapClosed</c>; subscribers filter by object themselves.
    /// The prefix records whether it was the current map before closing; when <c>ALay == null</c> vanilla returns at once without closing anything, and the postfix skips based on <c>mode</c>.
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

    /// <summary>Only <c>initAction</c> in NORMAL mode (current map) reaches here; the <c>NelM2DBase</c> override does not call base, so the override is patched too.</summary>
    [HarmonyPatch(typeof(NelM2DBase), nameof(NelM2DBase.mapActionInitted), new[] { typeof(Map2d) })]
    internal static class Patch_NelM2DBase_mapActionInitted_Lifecycle
    {
        [HarmonyPostfix]
        static void Postfix(Map2d Mp) => GameMapLifecycle.ActionInitialized(Mp);
    }

    /// <summary>Only <c>closeAction</c> in NORMAL mode (current map) reaches here; on map close it wraps up before <c>Map2d.close</c>.</summary>
    [HarmonyPatch(typeof(NelM2DBase), nameof(NelM2DBase.mapActionClosed), new[] { typeof(Map2d) })]
    internal static class Patch_NelM2DBase_mapActionClosed_Lifecycle
    {
        [HarmonyPostfix]
        static void Postfix(Map2d Mp) => GameMapLifecycle.ActionClosed(Mp);
    }
}
