using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using nel.gm;
using XX;

namespace CradleLoader.EscMenu.Patch
{
    /// <summary>
    /// Vanilla UiGameMenu has a dozen or so <c>BxCategory.getBtn((int)categ)</c> calls that use the category enum value as the button position: selection, check marks and the "can't enter" shake all go through them.
    /// Custom category values start at 12 while button positions start at 10, so lookup by position returns null (null reference on entering the category) or another category's button (wrong check mark).
    /// Replaces every <c>Designer.getBtn(int)</c> call in this class (including compiler-generated nested types, where lambdas and iterators live) with
    /// <see cref="GameMenuCategories.ButtonAt"/>: the stack holds the same two values, box and index, so the 0.29 and 0.30 IL patterns need not be told apart;
    /// ButtonAt decides whether it is the category list and whether to look up by name.
    /// </summary>
    [HarmonyPatch]
    internal static class Patch_UiGameMenu_CategoryButtonByValue
    {
        static readonly MethodInfo GetBtnByIndex = AccessTools.Method(typeof(Designer), nameof(Designer.getBtn), new[] { typeof(int) });
        static readonly MethodInfo ButtonAt = AccessTools.Method(typeof(GameMenuCategories), nameof(GameMenuCategories.ButtonAt));

        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodBase method in MethodsOf(typeof(UiGameMenu)))
            {
                if (PatchProcessor.ReadMethodBody(method).Any(pair => Equals(pair.Value, GetBtnByIndex)))
                {
                    yield return method;
                }
            }
        }

        static IEnumerable<MethodBase> MethodsOf(System.Type type)
        {
            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
            {
                if (!method.IsAbstract && !method.ContainsGenericParameters && method.GetMethodBody() != null)
                {
                    yield return method;
                }
            }

            foreach (System.Type nested in type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (nested.ContainsGenericParameters)
                {
                    continue;
                }

                foreach (MethodBase method in MethodsOf(nested))
                {
                    yield return method;
                }
            }
        }

        [HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (CodeInstruction instruction in instructions)
            {
                if ((instruction.opcode == OpCodes.Callvirt || instruction.opcode == OpCodes.Call)
                    && Equals(instruction.operand, GetBtnByIndex))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = ButtonAt;
                }

                yield return instruction;
            }
        }
    }
}
