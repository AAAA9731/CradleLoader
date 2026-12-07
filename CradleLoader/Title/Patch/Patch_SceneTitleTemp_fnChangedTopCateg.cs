using System;
using HarmonyLib;
using nel.title;
using XX;

namespace CradleLoader.Title.Patch
{
    /// <summary>
    /// Dispatches a main menu button click to the callback registered for that button in MainMenuAPI.
    /// Buttons without a registered callback (such as the vanilla buttons) are unaffected and keep the game's own logic.
    /// </summary>
    [HarmonyPatch(typeof(SceneTitleTemp), nameof(SceneTitleTemp.fnChangedTopCateg))]
    internal static class Patch_SceneTitleTemp_fnChangedTopCateg
    {
        [HarmonyPostfix]
        static void Postfix(BtnContainerRadio<aBtn> _B, int cur_value)
        {
            MainMenuAPI mainMenu = CLAPI.MainMenu;
            if (cur_value < 0 || mainMenu.CurrentOpenButton != null)
            {
                return;
            }

            aBtn btn = _B.Get(cur_value);
            if (mainMenu.TryGetCallback(btn.title, out Action callback))
            {
                // Catch exceptions so one bad button callback does not break the other main menu buttons.
                try
                {
                    callback();
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, $"running the callback of main menu button \"{btn.title}\"");
                }
            }
        }
    }
}
