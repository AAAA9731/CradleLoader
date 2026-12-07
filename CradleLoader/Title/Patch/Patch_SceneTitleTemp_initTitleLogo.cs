using HarmonyLib;
using nel.title;

namespace CradleLoader.Title.Patch
{
    /// <summary>
    /// Appends a CradleLoader version line under the version text at the bottom right of the title screen (<c>TxVer</c>, <c>aligny = BOTTOM</c>);
    /// it reuses that <c>TextRenderer</c> instead of creating another, to keep its fade-in and per-frame positioning that follows the logo.
    /// A language change resets the text and <see cref="Patch_SceneTitleTemp_fineTexts"/> appends it again; the text comes from <see cref="TitleVersionLine"/>.
    /// </summary>
    [HarmonyPatch(typeof(SceneTitleTemp), nameof(SceneTitleTemp.initTitleLogo))]
    internal static class Patch_SceneTitleTemp_initTitleLogo
    {
        [HarmonyPostfix]
        static void Postfix(SceneTitleTemp __instance)
        {
            TitleVersionLine.Append(__instance);
        }
    }
}
