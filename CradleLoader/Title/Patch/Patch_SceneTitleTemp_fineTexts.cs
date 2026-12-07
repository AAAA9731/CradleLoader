using HarmonyLib;
using nel.title;

namespace CradleLoader.Title.Patch
{
    /// <summary>
    /// On a language change <c>fineTexts</c> re-lays out the top buttons and rewrites the <c>TxVer</c> text, wiping
    /// the centering fix of <see cref="Patch_SceneTitleTemp_initButtons"/> and the version line appended by <see cref="Patch_SceneTitleTemp_initTitleLogo"/>,
    /// so both are reapplied after it runs. In the SENSITIVE_ANNOUNCE state <c>TxVer</c> is reused for the sensitive-content notice,
    /// and no version line is appended.
    /// </summary>
    [HarmonyPatch(typeof(SceneTitleTemp), nameof(SceneTitleTemp.fineTexts))]
    internal static class Patch_SceneTitleTemp_fineTexts
    {
        [HarmonyPostfix]
        static void Postfix(SceneTitleTemp __instance)
        {
            TitleMenuLayout.CenterTopRow(__instance);

            if (__instance.state != SceneTitleTemp.STATE.SENSITIVE_ANNOUNCE)
            {
                TitleVersionLine.Append(__instance);
            }
        }
    }
}
