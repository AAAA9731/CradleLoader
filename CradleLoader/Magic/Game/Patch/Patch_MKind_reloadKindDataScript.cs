using HarmonyLib;
using nel;

namespace CradleLoader.Magic.Game.Patch
{
    /// <summary>
    /// Injects custom <c>MKind</c> after <c>reloadKindDataScript</c> returns, when the original dictionary is filled.
    /// The method returns early when already loaded, so the Postfix may fire repeatedly; the injection is idempotent.
    /// </summary>
    [HarmonyPatch(typeof(MKind), nameof(MKind.reloadKindDataScript))]
    internal static class Patch_MKind_reloadKindDataScript
    {
        [HarmonyPostfix]
        private static void Postfix() => MagicKindInjector.Inject();
    }
}
