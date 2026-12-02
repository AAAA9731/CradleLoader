#if AIC_030_OR_GREATER
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using nel;
using CradleLoader.Enums;
using CradleLoader.Settings;
using XX;

namespace CradleLoader.Patch
{
    /// <summary>
    /// 让原版设置界面认得 <c>UiCFG.CATEG</c> 之外的自定义分类（0.30 起）。构造函数里改三处：
    /// <list type="bullet">
    /// <item>写死的分类数 <c>7</c>（三处 <c>ldc.i4.7</c>）换成扩展后的容量（<see cref="EnumTranspilers"/>），按枚举值索引的数组随之变长；</item>
    /// <item>"<c>list.Count &gt; 0</c> 才建页"换成 <see cref="SettingsTabs.EffectiveCount"/>，没有原版条目的自定义分类也建页；</item>
    /// <item>两处 <c>((CATEG)i).ToString()</c> 换成 <see cref="SettingsTabs.KeyOf"/>，自定义分类的页签 key 用分类 Id。</item>
    /// </list>
    /// 自定义分类的枚举值由 <see cref="CLAPI.Enums"/> 分配；页签 key 与枚举值的互查走原版 <c>FEnum&lt;CATEG&gt;</c>，分配时已一并写入，原版其余代码不必改。
    /// </summary>
    [HarmonyPatch(typeof(UiCFG), MethodType.Constructor,
        typeof(UiBoxDesignerFamily), typeof(UiBoxDesigner), typeof(UiBoxDesigner), typeof(Designer), typeof(bool), typeof(bool),
        typeof(UiCFG.FnCfgTabCreateAfter), typeof(bool))]
    internal static class Patch_UiCFG_Constructor_Categories
    {
        [HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo effectiveCount = AccessTools.Method(typeof(SettingsTabs), nameof(SettingsTabs.EffectiveCount));
            MethodInfo keyOf = AccessTools.Method(typeof(SettingsTabs), nameof(SettingsTabs.KeyOf));
            MethodInfo prepareEntries = AccessTools.Method(typeof(UiCFG), nameof(UiCFG.PrepareEntries));
            MethodInfo listCount = AccessTools.PropertyGetter(typeof(List<CfgEntry>), nameof(List<CfgEntry>.Count));
            MethodInfo toString = AccessTools.Method(typeof(object), nameof(ToString));

            List<CodeInstruction> code = instructions.ToList();
            EnumTranspilers.ReplaceConstantWithCapacity<UiCFG.CATEG>(code, 7, expected: 3, "the UiCFG constructor");

            int counts = 0;
            int keys = 0;

            for (int i = 0; i < code.Count; i++)
            {
                CodeInstruction ins = code[i];

                if (ins.Calls(prepareEntries))
                {
                    // PrepareEntries(list, (CATEG)num3, out has_new)：实参里第一个 ldloc 之后的那个 ldloc 就是循环变量 num3。
                    CodeInstruction loadSlot = FindSlotLoad(code, i);
                    int j = i + 1;
                    while (j < code.Count && j <= i + 4 && !code[j].Calls(listCount))
                    {
                        j++;
                    }

                    if (loadSlot != null && j < code.Count && code[j].Calls(listCount))
                    {
                        code[j].opcode = OpCodes.Call;
                        code[j].operand = effectiveCount;
                        code.Insert(j, new CodeInstruction(loadSlot.opcode, loadSlot.operand));
                        counts++;
                    }

                    continue;
                }

                // ldloca tmp; constrained. CATEG; callvirt Object::ToString → ldloca tmp; nop; call KeyOf(ref CATEG)
                if (ins.opcode == OpCodes.Constrained && ins.operand is Type t && t == typeof(UiCFG.CATEG)
                    && i + 1 < code.Count && code[i + 1].Calls(toString))
                {
                    ins.opcode = OpCodes.Nop;
                    ins.operand = null;
                    code[i + 1].opcode = OpCodes.Call;
                    code[i + 1].operand = keyOf;
                    keys++;
                }
            }

            if (counts != 1 || keys != 2)
            {
                throw new InvalidOperationException(
                    $"UiCFG constructor IL changed (count={counts}/1, toString={keys}/2); custom setting categories are unavailable.");
            }

            return code;
        }

        /// <summary>往回找 <c>PrepareEntries</c> 的第二个实参：<c>ldloc num3; conv.u1</c> 里的 ldloc。</summary>
        static CodeInstruction FindSlotLoad(List<CodeInstruction> code, int callIndex)
        {
            for (int k = callIndex - 1; k >= Math.Max(0, callIndex - 4); k--)
            {
                if (code[k].opcode == OpCodes.Conv_U1 && k > 0 && code[k - 1].IsLdloc())
                {
                    return code[k - 1];
                }
            }

            return null;
        }
    }

    /// <summary>每个分类页的内容建好之后：登记原版条目与页内按钮供搜索，自定义分类页收起原版"重置"按钮。</summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.createBoxDesignerContentMain))]
    internal static class Patch_UiCFG_createBoxDesignerContentMain
    {
        static void Postfix(UiCFG __instance, Designer CurTab, UiCFG.CATEG categ)
        {
            try
            {
                SettingsTabs.OnTabContentCreated(__instance, CurTab, categ);
            }
            catch (Exception e)
            {
                CLAPI.Errors.Report(e, $"registering settings tab {categ} for search");
            }
        }
    }

    /// <summary>修正原版两处把"第几个页签"当成枚举值取页的写法，见 <see cref="SettingsTabs.SelectedDesigner"/>。</summary>
    [HarmonyPatch]
    internal static class Patch_UiCFG_SelectedTabDesigner
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(UiCFG), nameof(UiCFG.quitStickSensitivityCheck));
            yield return AccessTools.Method(typeof(UiCFG), nameof(UiCFG.hideResetPrompt));
        }

        [HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            FieldInfo tabs = AccessTools.Field(typeof(UiCFG), nameof(UiCFG.ATabCateg));
            FieldInfo index = AccessTools.Field(typeof(UiCFG), nameof(UiCFG.selection_tab_index));
            MethodInfo selected = AccessTools.Method(typeof(SettingsTabs), nameof(SettingsTabs.SelectedDesigner));

            List<CodeInstruction> code = instructions.ToList();
            int replaced = 0;
            for (int i = 0; i + 2 < code.Count; i++)
            {
                // ldarg.0; ldfld ATabCateg; ldsfld selection_tab_index; ldelem.ref → ldarg.0; call SelectedDesigner(UiCFG)
                if (code[i].LoadsField(tabs) && code[i + 1].LoadsField(index) && code[i + 2].opcode == OpCodes.Ldelem_Ref)
                {
                    code[i].opcode = OpCodes.Call;
                    code[i].operand = selected;
                    code.RemoveRange(i + 1, 2);
                    replaced++;
                }
            }

            if (replaced == 0)
            {
                throw new InvalidOperationException($"Could not find ATabCateg[selection_tab_index] inside UiCFG.{original.Name}.");
            }

            return code;
        }
    }

    /// <summary>自定义分类页签获得焦点时说明框显示分类说明。</summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.getDesc))]
    internal static class Patch_UiCFG_getDesc
    {
        static bool Prefix(UiCFG __instance, ref string __result)
            => !SettingsTabs.TryDescription(__instance, out __result);
    }

    /// <summary>左右键 / LT RT 切换设置分类时跳过被搜索禁用的页签；只作用于当前设置界面的页签行。</summary>
    [HarmonyPatch(typeof(ColumnRow), "fnSlided")]
    internal static class Patch_ColumnRow_fnSlided
    {
        static bool Prefix(ColumnRow __instance, ref int move, ref bool __result)
        {
            if (SettingsTabs.AdjustSlide(__instance, ref move))
            {
                return true;
            }

            __result = false;
            return false;
        }
    }
}
#endif
