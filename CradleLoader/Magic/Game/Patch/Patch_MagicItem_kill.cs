using HarmonyLib;
using nel;

namespace CradleLoader.Magic.Game.Patch
{
    /// <summary>
    /// Postfix of vanilla <c>MagicItem.kill</c>; hands the middle-layer instance to the cancellation pump. Not hooked on <c>releasePooledObject</c>:
    /// it is called in several places with different arguments and cannot serve as a "magic ended" signal. <c>kill</c> may be called more than once, so <c>OnKilled</c> must be idempotent.
    /// </summary>
    [HarmonyPatch(typeof(MagicItem), nameof(MagicItem.kill))]
    internal static class Patch_MagicItem_kill
    {
        [HarmonyPostfix]
        private static void Postfix(MagicItem __instance) => MagicRuntimeHost.OnKilled(__instance);
    }
}
