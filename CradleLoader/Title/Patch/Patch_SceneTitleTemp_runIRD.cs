using HarmonyLib;
using nel.title;
using UnityEngine;

namespace CradleLoader.Title.Patch
{
    /// <summary>
    /// Per-frame title screen driver: advances the window button's fade-in, detects its closing and forwards the cancel key; reapplies the top button centering fix every frame
    /// (internal layout recalculation has no separate hook point and wipes the fix, so it is reasserted each frame; CenterTopRow is cheap).
    /// </summary>
    [HarmonyPatch(typeof(SceneTitleTemp), nameof(SceneTitleTemp.runIRD))]
    internal static class Patch_SceneTitleTemp_runIRD
    {
        [HarmonyPostfix]
        static void Postfix(SceneTitleTemp __instance)
        {
            API.TemporaryWorldRuntime.TitleFrame(__instance);
            TitleMenuLayout.CenterTopRow(__instance);

            // Fade-in of title notices (see TitleOverlays); must come before the return below to take effect.
            TitleOverlays.AdvanceFade(Time.deltaTime);

            // While a notice is shown, suppress the language row, external link buttons and bottom key hints; this must be in the Postfix,
            // because vanilla runIRD rewrites these alphas every frame and only values written after it stick.
            TitleChrome.Apply(__instance, TitleOverlays.IsShowing);

            MainMenuAPI mainMenu = CLAPI.MainMenu;
            if (mainMenu.CurrentOpenButton == null)
            {
                return;
            }

            TitleCommandBar.AdvanceFade(__instance, Time.deltaTime);

            // Runs after vanilla runIRD: vanilla has already seen this frame's cancel key (it ignores it in the sentinel state), so one press is not used twice.
            mainMenu.PollOpenWindow();
        }
    }
}
