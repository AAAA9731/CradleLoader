#if AIC_030_OR_GREATER
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using nel;
using CradleLoader.Settings;
using XX;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// Adds two checkboxes, "CradleLoader settings" and "Mod settings", to the "Restore default settings" prompt; see <see cref="SettingsResetPrompt"/>.
    /// The transpiler changes two places: two items are appended to the checkbox text array before it is assigned to <c>DsnDataChecks.keys</c>, and the prompt height constant 270 grows by two rows.
    /// </summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.initResetPrompt))]
    internal static class Patch_UiCFG_initResetPrompt
    {
        [HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            FieldInfo checksKeys = AccessTools.Field(typeof(DsnDataChecks), nameof(DsnDataChecks.keys));
            MethodInfo extendKeys = AccessTools.Method(typeof(SettingsResetPrompt), nameof(SettingsResetPrompt.ExtendKeys));
            MethodInfo height = AccessTools.Method(typeof(SettingsResetPrompt), nameof(SettingsResetPrompt.Height));

            List<CodeInstruction> code = instructions.ToList();
            int keys = 0;
            int heights = 0;
            for (int i = 0; i < code.Count; i++)
            {
                if (code[i].StoresField(checksKeys))
                {
                    code.Insert(i, new CodeInstruction(OpCodes.Call, extendKeys));
                    i++;
                    keys++;
                }
                else if (code[i].opcode == OpCodes.Ldc_R4 && code[i].operand is float f && f == 270f)
                {
                    code.Insert(i + 1, new CodeInstruction(OpCodes.Call, height));
                    i++;
                    heights++;
                }
            }

            if (keys != 1 || heights != 1)
            {
                throw new InvalidOperationException(
                    $"UiCFG.initResetPrompt IL changed (checks keys={keys}/1, height={heights}/1); the extra reset entries are unavailable.");
            }

            return code;
        }

        static void Postfix(UiCFG __instance)
        {
            try
            {
                SettingsResetPrompt.AfterOpen(__instance);
            }
            catch (Exception e)
            {
                CLAPI.Errors.Report(e, "preparing the reset prompt");
            }
        }
    }

    /// <summary>On "Reset", first resets the checked CradleLoader / mod settings, then hands over to the game for its own items.</summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.fnClickResetPrompt))]
    internal static class Patch_UiCFG_fnClickResetPrompt
    {
        static void Prefix(UiCFG __instance, aBtn B)
        {
            if (B == null || B.title != "&&Reset")
            {
                return;
            }

            try
            {
                SettingsResetPrompt.OnSubmit(__instance);
            }
            catch (Exception e)
            {
                CLAPI.Errors.Report(e, "resetting CradleLoader / mod settings");
            }
        }
    }
}
#endif
