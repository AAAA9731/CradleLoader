using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using nel.title;

namespace CradleLoader.Title.Patch
{
    /// <summary>
    /// Writes the button list registered in MainMenuAPI into the main menu, replacing the game's fixed 4-button layout.
    /// </summary>
    [HarmonyPatch(typeof(SceneTitleTemp), nameof(SceneTitleTemp.initButtons))]
    internal static class Patch_SceneTitleTemp_initButtons
    {
        // Atop_btn_keys is readonly and the Publicizer does not strip readonly, so it is still assigned through FieldInfo.SetValue.
        static readonly FieldInfo AtopBtnKeysField = AccessTools.Field(typeof(SceneTitleTemp), nameof(SceneTitleTemp.Atop_btn_keys));

        [HarmonyPrefix]
        static void Prefix(SceneTitleTemp __instance)
        {
            CLAPI.MainMenu.Current = __instance;
            AtopBtnKeysField.SetValue(__instance, CLAPI.MainMenu.BuildButtonKeys());
        }

        /// <summary>
        /// After buttons are created/rebuilt, fixes the centering of the last wrapped row; CenterTopRow is idempotent, so repeated calls are harmless.
        /// The fix after a rebuild caused by a language change: see <see cref="Patch_SceneTitleTemp_fineTexts"/>.
        /// </summary>
        [HarmonyPostfix]
        static void Postfix(SceneTitleTemp __instance)
        {
            TitleMenuLayout.CenterTopRow(__instance);
        }

        /// <summary>
        /// The original method hardcodes container position/height, column count, button width divisor and list capacity for 4 buttons; here they are
        /// computed from <c>Atop_btn_keys.Length</c> (the number of registered buttons), and the column count is additionally capped by <c>TitleMenuLayout.ButtonColumns</c>
        /// at MaxButtonsPerRow, so more buttons do not overflow a single row or keep getting narrower.
        /// </summary>
        [HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);

            // pixel_y 134f -> TitleMenuLayout.TopRowY(Atop_btn_keys.Length)
            codeMatcher.MatchStartForward(new CodeMatch(OpCodes.Ldsfld),
                                          new CodeMatch(OpCodes.Neg),
                                          new CodeMatch(OpCodes.Ldc_R4))
                       .ThrowIfInvalid("Could not find the IL pattern for the top button container vertical position constant 134")
                       .Advance(2)
                       .SetInstructionAndAdvance(new CodeInstruction(OpCodes.Ldarg_0))
                       .InsertAndAdvance(LoadButtonCount())
                       .InsertAndAdvance(CodeInstruction.Call(typeof(TitleMenuLayout), nameof(TitleMenuLayout.TopRowY)));

            // pixel_h 54f -> TitleMenuLayout.TopRowHeight(Atop_btn_keys.Length)
            codeMatcher.MatchStartForward(new CodeMatch(OpCodes.Conv_R4),
                                          new CodeMatch(OpCodes.Ldc_R4),
                                          new CodeMatch(OpCodes.Ldc_I4_1))
                       .ThrowIfInvalid("Could not find the IL pattern for the top button container height constant 54")
                       .Advance(1)
                       .SetInstructionAndAdvance(new CodeInstruction(OpCodes.Ldarg_0))
                       .InsertAndAdvance(LoadButtonCount())
                       .InsertAndAdvance(CodeInstruction.Call(typeof(TitleMenuLayout), nameof(TitleMenuLayout.TopRowHeight)));

            // clms = 4 -> clms = TitleMenuLayout.ButtonColumns(Atop_btn_keys.Length)
            codeMatcher.MatchStartForward(new CodeMatch(OpCodes.Stfld),
                                          new CodeMatch(OpCodes.Dup),
                                          new CodeMatch(OpCodes.Ldc_I4_4))
                       .Advance(2)
                       .SetInstructionAndAdvance(new CodeInstruction(OpCodes.Ldarg_0))
                       .InsertAndAdvance(LoadButtonColumns());

            // w = (num - 40f - 4f) / 4f -> divisor becomes (float)TitleMenuLayout.ButtonColumns(Atop_btn_keys.Length)
            codeMatcher.MatchStartForward(new CodeMatch(OpCodes.Sub),
                                          new CodeMatch(OpCodes.Ldc_R4),
                                          new CodeMatch(OpCodes.Sub),
                                          new CodeMatch(OpCodes.Ldc_R4))
                       .Advance(3)
                       .SetInstructionAndAdvance(new CodeInstruction(OpCodes.Ldarg_0))
                       .InsertAndAdvance(LoadButtonColumns())
                       .InsertAndAdvance(new CodeInstruction(OpCodes.Conv_R4));

            // new List<aBtn>(4) -> new List<aBtn>(Atop_btn_keys.Length)
            codeMatcher.MatchStartForward(new CodeMatch(OpCodes.Ldfld),
                                          new CodeMatch(OpCodes.Ldc_I4_4))
                       .Advance(1)
                       .SetInstructionAndAdvance(new CodeInstruction(OpCodes.Ldarg_0))
                       .InsertAndAdvance(LoadButtonCount());

            return codeMatcher.Instructions();
        }

        /// <summary>
        /// Emits IL for `Atop_btn_keys.Length` (after a preceding Ldarg_0). Each call returns new instances,
        /// so several insertion points do not share the same CodeInstruction objects.
        /// </summary>
        static CodeInstruction[] LoadButtonCount()
        {
            return
            [
                new CodeInstruction(OpCodes.Ldfld, AtopBtnKeysField),
                new CodeInstruction(OpCodes.Ldlen),
                new CodeInstruction(OpCodes.Conv_I4),
            ];
        }

        /// <summary>
        /// Emits IL for `TitleMenuLayout.ButtonColumns(Atop_btn_keys.Length)` (after a preceding Ldarg_0),
        /// i.e. the number of columns per row after wrapping (at most MaxButtonsPerRow).
        /// </summary>
        static CodeInstruction[] LoadButtonColumns()
        {
            return
            [
                new CodeInstruction(OpCodes.Ldfld, AtopBtnKeysField),
                new CodeInstruction(OpCodes.Ldlen),
                new CodeInstruction(OpCodes.Conv_I4),
                CodeInstruction.Call(typeof(TitleMenuLayout), nameof(TitleMenuLayout.ButtonColumns)),
            ];
        }
    }
}
