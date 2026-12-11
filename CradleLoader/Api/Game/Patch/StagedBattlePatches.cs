using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using nel;
using nel.smnp;

namespace CradleLoader.API.Patch
{
    /// <summary>The fight of a staged point is never run, so it spawns nothing and never ends by itself.</summary>
    [HarmonyPatch]
    internal static class Patch_SummonerPlayer_StagedRun
    {
        static IEnumerable<MethodBase> TargetMethods() => typeof(SummonerPlayer).Assembly.GetTypes()
            .Where(t => typeof(SummonerPlayer).IsAssignableFrom(t))
            .Select(t => (MethodBase)AccessTools.DeclaredMethod(t, nameof(SummonerPlayer.run), new[] { typeof(float) }))
            .Where(m => m != null);

        static bool Prefix(SummonerPlayer __instance, ref bool __result)
        {
            if (!CLAPI.Game.Battles.IsStaged(__instance.Summoner)) return true;
            __result = true;
            return false;
        }
    }

    /// <summary>The fight of a staged point loads no enemies. Runs after other mods' postfixes, which may have filled the list.</summary>
    [HarmonyPatch]
    internal static class Patch_SummonerPlayer_StagedContent
    {
        static IEnumerable<MethodBase> TargetMethods() => typeof(SummonerPlayer).Assembly.GetTypes()
            .Where(t => typeof(SummonerPlayer).IsAssignableFrom(t))
            .Select(t => (MethodBase)AccessTools.DeclaredMethod(t, nameof(SummonerPlayer.prepareEnemyConentFromScript)))
            .Where(m => m != null);

        [HarmonyPriority(Priority.Last)]
        static void Postfix(SummonerPlayer __instance, List<SmnEnemyKind> AKindL)
        {
            if (CLAPI.Game.Battles.IsStaged(__instance.Summoner)) AKindL.Clear();
        }
    }

    /// <summary>A won fight publishes BattleWon; at a quiet point it then closes as if ended by code, so the game's victory never starts.</summary>
    [HarmonyPatch(typeof(EnemySummoner), nameof(EnemySummoner.close))]
    internal static class Patch_EnemySummoner_BattleWon
    {
        static void Prefix(EnemySummoner __instance, ref bool defeated)
        {
            // Only the running fight can be won; close is also called on summoners that are not running.
            if (!defeated || !ReferenceEquals(EnemySummoner.ActiveScript, __instance)) return;
            M2LpSummon point = __instance.getSummonedArea();
            bool quiet = StagedBattleRuntime.IsQuiet(point);
            GameCallbackChannels.BattleWon.Publish(() => new BattleWonEventArgs(point, quiet));
            if (quiet) defeated = false;
        }
    }
}
