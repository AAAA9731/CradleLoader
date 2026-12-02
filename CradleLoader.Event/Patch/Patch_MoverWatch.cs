using System;
using HarmonyLib;
using m2d;
using CradleLoader.Event.Game;

namespace CradleLoader.Event.Patch
{
    /// <summary>mover 被移出地图。</summary>
    [HarmonyPatch(typeof(Map2d), nameof(Map2d.removeMover), new[] { typeof(M2Mover) })]
    internal static class Patch_Map2d_removeMover_MoverWatch
    {
        [HarmonyPostfix]
        private static void Postfix() => PevtMoverWatch.Notify();
    }

    /// <summary>mover 被销毁（各子类的 destruct 都调到这里）。</summary>
    [HarmonyPatch(typeof(M2Mover), nameof(M2Mover.destruct), new Type[0])]
    internal static class Patch_M2Mover_destruct_MoverWatch
    {
        [HarmonyPostfix]
        private static void Postfix() => PevtMoverWatch.Notify();
    }

    /// <summary>整张地图关掉，上面的 mover 一并不在了。</summary>
    [HarmonyPatch(typeof(Map2d), nameof(Map2d.close), new Type[0])]
    internal static class Patch_Map2d_close_MoverWatch
    {
        [HarmonyPostfix]
        private static void Postfix() => PevtMoverWatch.Notify();
    }
}
