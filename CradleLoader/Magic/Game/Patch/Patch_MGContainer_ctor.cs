using HarmonyLib;
using nel;

namespace CradleLoader.Magic.Game.Patch
{
    /// <summary>
    /// Installs custom holders after each <c>MGContainer</c> is built. Every map creates a new <c>MGContainer</c>,
    /// and the holder dictionary is private to the container, so this runs once per map.
    /// </summary>
    [HarmonyPatch(typeof(MGContainer), MethodType.Constructor, new[] { typeof(NelM2DBase) })]
    internal static class Patch_MGContainer_ctor
    {
        [HarmonyPostfix]
        private static void Postfix(MGContainer __instance) => MagicHolderInstaller.Install(__instance);
    }
}
