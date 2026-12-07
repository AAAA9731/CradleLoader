#nullable enable
using System;
using CradleLoader.API;
using HarmonyLib;
using m2d;
using nel;

namespace CradleLoader.AI;

/// <summary>
/// Hook points for replacement rules. Enemies after <c>NelEnemy.appear(Map2d, NOD.BasicData)</c> (NAI exists by then),
/// vanilla NPCs after <c>M2EventItem.appear(Map2d)</c>.
/// The patches are on base class methods, so subclass overrides must call base to reach them.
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
