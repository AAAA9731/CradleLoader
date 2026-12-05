#nullable enable
using System;
using CradleLoader.API;
using HarmonyLib;
using m2d;
using nel;

namespace CradleLoader.AI;

/// <summary>
/// 替换规则的挂接点。敌人在 <c>NelEnemy.appear(Map2d, NOD.BasicData)</c> 之后（此时 NAI 已创建），
/// 原版 NPC 在 <c>M2EventItem.appear(Map2d)</c> 之后。
/// 补丁挂在基类方法上，子类重写时须经 base 调用才会进入补丁。
/// </summary>
internal static class AIReplacePatches
{
    static bool applied;

    internal static void Apply()
    {
        if (applied) return;
        applied = true;

        var harmony = new Harmony("CradleLoader.AI.Replace");
        harmony.Patch(AccessTools.Method(typeof(NelEnemy), nameof(NelEnemy.appear), new[] { typeof(Map2d), typeof(NOD.BasicData) }),
            postfix: new HarmonyMethod(typeof(AIReplacePatches), nameof(AfterEnemyAppear)));
        harmony.Patch(AccessTools.Method(typeof(M2EventItem), nameof(M2EventItem.appear), new[] { typeof(Map2d) }),
            postfix: new HarmonyMethod(typeof(AIReplacePatches), nameof(AfterNpcAppear)));
    }

    static void AfterEnemyAppear(NelEnemy __instance)
    {
        try
        {
            AIReplaceRegistry.OnEnemyAppear(__instance);
        }
        catch (Exception ex)
        {
            CLAPI.Errors.Report(ex, "CradleLoader.AI replace enemy");
        }
    }

    static void AfterNpcAppear(M2EventItem __instance)
    {
        try
        {
            AIReplaceRegistry.OnNpcAppear(__instance);
        }
        catch (Exception ex)
        {
            CLAPI.Errors.Report(ex, "CradleLoader.AI replace NPC");
        }
    }
}
