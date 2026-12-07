using System;
using HarmonyLib;
using nel;
using CradleLoader.Settings;
using XX;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// Hooks the mod settings page into the game's settings screen: rewrites the constructor's <c>ref</c> parameter <c>_FnDesignerCreateAfter</c> (the game's extension point)
    /// to add the "Mod Settings" button at the end of the first page (<c>MAIN</c> in 0.29, <c>general</c> in 0.30) once it is built; it chains rather than replaces, and runs before the original delegate,
    /// so the "Quit Game" button added by the in-game menu stays last. The page itself is built after construction; see <see cref="ModSettingsPage"/>.
    /// </summary>
#if AIC_030_OR_GREATER
    [HarmonyPatch(typeof(UiCFG), MethodType.Constructor,
        typeof(UiBoxDesignerFamily), typeof(UiBoxDesigner), typeof(UiBoxDesigner), typeof(Designer), typeof(bool), typeof(bool),
        typeof(UiCFG.FnCfgTabCreateAfter), typeof(bool))]
#else
    [HarmonyPatch(typeof(UiCFG), MethodType.Constructor,
        typeof(UiBoxDesigner), typeof(UiBoxDesigner), typeof(Designer), typeof(bool), typeof(bool),
        typeof(UiCFG.FnCfgTabCreateAfter), typeof(bool))]
#endif
    internal static class Patch_UiCFG_Constructor
    {
        static void Prefix(UiCFG __instance, UiBoxDesigner _Bx, bool _is_title,
                           ref UiCFG.FnCfgTabCreateAfter _FnDesignerCreateAfter)
        {
            UiCFG.FnCfgTabCreateAfter original = _FnDesignerCreateAfter;
            CLSettingsScreen.BeginScreen(__instance);
            ModSettingsPage.Forget(null);

#if AIC_030_OR_GREATER
            _FnDesignerCreateAfter = (Designer tab, UiCFG.CATEG category) =>
            {
                if (category == UiCFG.CATEG.general)
                {
                    AddOpenButton(__instance, tab, category.ToString());
                }

                original?.Invoke(tab, category);
            };
#else
            _FnDesignerCreateAfter = (Designer tab, string key) =>
            {
                if (key == UiCFG.tab_main)
                {
                    AddOpenButton(__instance, tab, null);
                }

                original?.Invoke(tab, key);
            };
#endif

            // The values now are the baseline "Cancel" rolls back to.
            SettingsStore.Snapshot();

            // The panel must shrink before the constructor fixes its height from BxOut.use_h, otherwise the scroll area does not shrink with it.
            if (SettingsSearchWindow.Wanted(_is_title))
            {
                SettingsSearchWindow.ShrinkPanel(_Bx);
            }
        }

        static void AddOpenButton(UiCFG cfg, Designer tab, string key)
        {
            try
            {
                ModSettingsPage.AddOpenButton(cfg, tab, key);
            }
            catch (Exception e)
            {
                CLAPI.Errors.Report(e, "adding the mod settings button");
            }
        }

        /// <summary>All pages are built: builds the mod settings page; the records are fresh, so the search box can be placed.</summary>
        static void Postfix(UiCFG __instance, UiBoxDesigner _Bx, bool _is_title)
        {
#if AIC_030_OR_GREATER
            SettingsTabs.AfterConstruct(__instance);
#endif

            try
            {
                ModSettingsPage.Build(__instance);
            }
            catch (Exception e)
            {
                // A failed page build must not break the whole settings screen; at worst the "Mod Settings" button does nothing.
                ModSettingsPage.Forget(null);
                CLAPI.Errors.Report(e, "building the mod settings page");
            }

            // The condition must match the Prefix, otherwise the panel shrinks without a search box and leaves a gap.
            if (SettingsSearchWindow.Wanted(_is_title))
            {
                SettingsSearchWindow.ShowUnder(_Bx);
            }
        }
    }
}
