using HarmonyLib;
using nel;

namespace CradleLoader.Magic.Game.Patch
{
    /// <summary>
    /// Injects MKind once more before a save loads. <c>MagicSelector.readBinaryFrom</c> reads each <c>ushort</c> and calls <c>MKind.Get</c>,
    /// silently skipping entries it cannot find, so custom magic the player has learned would disappear without notice. The Postfix of <c>MKind.reloadKindDataScript</c>
    /// has usually injected already; this is the fallback.
    /// </summary>
    [HarmonyPatch(typeof(MagicSelector), nameof(MagicSelector.readBinaryFrom))]
    internal static class Patch_MagicSelector_readBinaryFrom
    {
        [HarmonyPrefix]
        private static void Prefix() => MagicKindInjector.Inject();
    }
}
