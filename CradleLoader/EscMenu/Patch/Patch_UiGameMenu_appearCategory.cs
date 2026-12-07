using HarmonyLib;
using nel.gm;
using XX;

namespace CradleLoader.EscMenu.Patch
{
    /// <summary>
    /// When ct falls within the custom categories registered in GameMenuCategories, takes over the display and skips the vanilla method with <c>return false</c>
    /// (otherwise an unknown CATEG value just falls to the default branch and shows placeholder text); so the state sync vanilla does before and after the switch
    /// (especially <c>appear_categ = ct</c>) must be done by hand, or confirm, focus and repeated switching conflict.
    /// </summary>
    [HarmonyPatch(typeof(UiGameMenu), nameof(UiGameMenu.appearCategory))]
    internal static class Patch_UiGameMenu_appearCategory
    {
        [HarmonyPrefix]
        static bool Prefix(UiGameMenu __instance, CATEG ct, bool force)
        {
            if (!GameMenuCategories.TryGetCategory((int)ct, out GameMenuCategories.CategoryRegistration reg))
            {
                return true;
            }

            IN.clearPushDown(true);
            if (!force && __instance.appear_categ == ct)
            {
                return false;
            }
            if (!force && __instance.appear_categ != ct && __instance.af >= (float)(__instance.BXR_DELAYT + 2))
            {
                SND.Ui.play("tool_changegear", false);
            }

            __instance.quitAppearCategory();
            __instance.EditFocusInitTo = null;
            __instance.appear_categ = ct;
            // A category registered after the menu was built was not counted in the array at Awake.
            GameMenuCategories.CategoryValues.EnsureCapacity(ref __instance.AGmcCache);
            __instance.AppearC = __instance.AGmcCache[(int)ct] ??= new GameMenuCategoryController(__instance, ct, reg);
            __instance.BxRRemake(force);
            __instance.AppearC?.initAppearWhole();

            if (__instance.waiting_categ_for_ != CATEG._NOUSE)
            {
                if (ct != __instance.waiting_categ_for_)
                {
                    __instance.BxR.hide();
                }
                else
                {
                    __instance.BxR.bind();
                }
            }

            return false;
        }
    }
}
