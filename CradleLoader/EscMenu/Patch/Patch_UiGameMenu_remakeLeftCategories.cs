using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using nel;
using nel.gm;
using XX;

namespace CradleLoader.EscMenu.Patch
{
    /// <summary>
    /// Appends the custom categories registered through CLAPI.Game.Menu.AddCategory after the vanilla left category list (categ_0..categ_9);
    /// with too many categories, uses a fixed row height + scroll bar instead of shrinking rows without limit.
    /// </summary>
    [HarmonyPatch(typeof(UiGameMenu), nameof(UiGameMenu.remakeLeftCategories))]
    internal static class Patch_UiGameMenu_remakeLeftCategories
    {
        [HarmonyPrefix]
        static void Prefix(UiGameMenu __instance)
        {
            GameMenuCategories.CategoryBox = __instance.BxCategory;
            __instance.BxCategory.use_scroll = GameMenuCategories.ShouldScrollCategories;

            // Force one Clear()+init() so the use_scroll just set takes effect in this rebuild.
            __instance.BxCategory.Clear();
            __instance.BxCategory.init();
        }

        /// <summary>
        /// Appends custom category buttons. The title follows the vanilla "categ_" + index form; the three vanilla callbacks only parse an integer from the title without range checks, so selection, highlight and state sync use vanilla logic.
        /// The display name is evaluated here (<c>&amp;&amp;key</c> allowed): vanilla rebuilds the category list after a language change (when <c>ui_lang</c> does not match), so custom categories follow.
        /// </summary>
        [HarmonyPostfix]
        static void Postfix(UiGameMenu __instance)
        {
            UiBoxDesigner bxCategory = __instance.BxCategory;
            IReadOnlyList<GameMenuCategories.CategoryRegistration> categories = GameMenuCategories.Categories;
            for (int i = 0; i < categories.Count; i++)
            {
                GameMenuCategories.CategoryRegistration reg = categories[i];
                int categIndex = (int)reg.Value;
                bxCategory.addButton(new DsnDataButton
                {
                    name = "categ_" + categIndex,
                    title = "categ_" + categIndex,
                    skin = "ui_category",
                    skin_title = CLAPI.Localization.Text(reg.DisplayName),
                    w = bxCategory.use_w,
                    h = (bxCategory.h - bxCategory.margin_in_tb) / GameMenuCategories.CategoryRowDivisor() - 8f,
                    hover_to_select = true,
                    navi_auto_fill = false,
                    fnHover = __instance.fnHoverCategory,
                    fnOut = __instance.fnOutCategory,
                    fnClick = __instance.fnClickCategory,
                });
                bxCategory.Br();
            }
        }

        /// <summary>
        /// Replaces the hard-coded divisor 10 in the row height calculation with the runtime GameMenuCategories.CategoryRowDivisor(),
        /// so row height follows the actual number of registered categories; the loop bound is unchanged, and the original loop still builds vanilla buttons 0..9.
        /// </summary>
        [HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);

            // (BxCategory.h - BxCategory.margin_in_tb) / 10f -> ... / GameMenuCategories.CategoryRowDivisor()
            codeMatcher.MatchStartForward(new CodeMatch(OpCodes.Ldfld),
                                          new CodeMatch(OpCodes.Ldfld),
                                          new CodeMatch(OpCodes.Sub),
                                          new CodeMatch(OpCodes.Ldc_R4))
                       .ThrowIfInvalid("Could not find the IL pattern for the remakeLeftCategories row height divisor")
                       .Advance(3)
                       .SetInstructionAndAdvance(CodeInstruction.Call(typeof(GameMenuCategories), nameof(GameMenuCategories.CategoryRowDivisor)));

            return codeMatcher.Instructions();
        }
    }
}
