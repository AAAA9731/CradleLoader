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
    /// 原版 UiGameMenu 有十几处 <c>BxCategory.getBtn((int)categ)</c>，拿分类枚举值当按钮位置：选中、勾选、"进不去"时的抖动都走这里。
    /// 自定义分类的值从 12 起、按钮位置从 10 起，按位置取会拿到 null（进分类时空引用）或别的分类的按钮（勾错）。
    /// 把这个类（连同编译器生成的嵌套类型，lambda 和迭代器在那里）里所有 <c>Designer.getBtn(int)</c> 调用换成
    /// <see cref="GameMenuCategories.ButtonAt"/>：栈上同样是盒子和下标两个值，不用分辨 0.29、0.30 各自的 IL 写法；
    /// 是不是分类列表、要不要改按名字取由 ButtonAt 判断。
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
