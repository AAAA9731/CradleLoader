using System;
using HarmonyLib;
using nel;
using nel.gm;
using CradleLoader.Settings;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// The "Settings" category of the in-game ESC menu: changes <c>subarea_btm_clms/rows</c> from 0 to 1,
    /// using the game's bottom sub-area mechanism to request an area for the settings search box (the same route as the enhancer/skill categories).
    /// It patches the base class constructor because these fields are readonly and can only be changed here through ref parameters.
    /// </summary>
    [HarmonyPatch(typeof(UiGMC), MethodType.Constructor,
        typeof(UiGameMenu), typeof(CATEG), typeof(bool),
        typeof(byte), typeof(byte), typeof(byte), typeof(byte), typeof(float), typeof(float))]
    internal static class Patch_UiGMC_Constructor
    {
        static void Prefix(CATEG _categ,
                           ref byte _subarea_btm_clms, ref byte _subarea_btm_rows,
                           ref float _subarea_btm_row_height)
        {
            if (_categ != CATEG.CONFIG)
            {
                return;
            }

            // The game passes 0,0,0,0; if another mod already changed these two values, leave them to it without overwriting.
            if (_subarea_btm_clms != 0 || _subarea_btm_rows != 0)
            {
                Plugin.Logger.LogWarning(
                    "[CradleLoader.Settings] The in-game settings category already has a bottom subarea; the search box is not added there.");
                return;
            }

            _subarea_btm_clms = 1;
            _subarea_btm_rows = 1;
            _subarea_btm_row_height = SettingsSearchBox.SubareaRowScale;
        }
    }

    /// <summary>
    /// Draws the search bar into the bottom sub-area requested above. It is on a virtual method of the base class, so it filters by CATEG.CONFIG
    /// (other categories reach the same method body); the original method returning true means the content was restored from cache and must not be redrawn.
    /// </summary>
    [HarmonyPatch(typeof(UiGMC), "initAppearSubAreaInner")]
    internal static class Patch_UiGMC_initAppearSubAreaInner
    {
        static void Postfix(UiGMC __instance, UiBoxDesigner Ds, bool is_top, ref bool __result)
        {
            if (__result || is_top || Ds == null || __instance.categ != CATEG.CONFIG)
            {
                return;
            }

            try
            {
                Ds.init();
                SettingsSearchBox.Build(Ds);
                __result = true;
            }
            catch (Exception e)
            {
                // A failed search bar must not break the whole ESC menu; at worst the bottom strip stays empty.
                CLAPI.Errors.Report(e, "building the search box in the in-game settings menu");
            }
        }
    }
}
