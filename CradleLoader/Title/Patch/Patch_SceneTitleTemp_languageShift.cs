using HarmonyLib;
using nel.title;

namespace CradleLoader.Title.Patch
{
    /// <summary>
    /// While a title notice (see <see cref="TitleOverlays"/>) is shown, blocks the LTab/RTab language-switch shortcuts:
    /// the notice only lowers the buttons' alpha, and keyboard/gamepad input skips hit testing and would still trigger <c>languageShift</c>,
    /// which is the only keyboard entry for switching language, so it is blocked here rather than where keys are read. The notice's own arrow-key language switch is unaffected.
    /// </summary>
    [HarmonyPatch(typeof(SceneTitleTemp), nameof(SceneTitleTemp.languageShift))]
    internal static class Patch_SceneTitleTemp_languageShift
    {
        [HarmonyPrefix]
        static bool Prefix() => !TitleOverlays.IsShowing;
    }
}
