#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using CradleLoader.API;
using HarmonyLib;
using m2d;
using nel;
using PixelLiner;
using UnityEngine;
using XX;

namespace CradleLoader.AI;

/// <summary>
/// Spawns allied monsters (<see cref="AIAPI.Allies.Spawn"/>). The flow matches the sudden appearance of the game's <c>SummonerPlayer</c>, but without a summoner:
/// resources loaded (<see cref="Prepare"/>) → <c>NDAT.createByKey</c> → set position, key, smn_xorsp → <c>assignMover</c> (which calls appear; NAI is created in appear)
/// → <c>setTo</c> → <c>quitSummonAndAppear</c>. Summoner is null, so vanilla summoner counters and callbacks do not run.
/// </summary>
internal static class AiAllySpawner
{
    static long nextKey;

    // While Prepare calls NDAT.getResources, the loadMaterialPxl postfix records here the PXLs this enemy needs.
    static List<PxlCharacter>? capturing;

    internal static void OnPxlRequested(PxlCharacter? pc) => capturing?.Add(pc!);

    /// <summary>Resource state: all loaded, still loading, or one failed to load (PXL error or unavailable).</summary>
    internal enum ResourceState
    {
        Ready,
        Loading,
        Failed,
    }

    /// <summary>
    /// Starts (or continues) loading the enemy's resources (the game's <c>NDAT.getResources</c>) and returns whether its PXLs are all loaded.
    /// The game only prepares resources for the enemies on a map when entering it; enemies spawned while the map is open must wait for their PXLs to load.
    /// </summary>
    internal static bool Prepare(string enemyId) => PrepareResources(enemyId) == ResourceState.Ready;

    static ResourceState PrepareResources(string enemyId)
    {
        if (string.IsNullOrEmpty(enemyId) || !NDAT.getTypeAndId(enemyId).valid)
            throw new ArgumentException($"Enemy id '{enemyId}' is not defined.", nameof(enemyId));
        if (!(CLAPI.Game.World.CurrentMap?.M2D is NelM2DBase m2d)) return ResourceState.Loading;

        var pcs = new List<PxlCharacter>();
        capturing = pcs;
        try
        {
            NDAT.getResources(m2d, enemyId);
        }
        finally
        {
            capturing = null;
        }
        // Check failures first so a PXL that already reported an error is not taken as still loading.
        foreach (PxlCharacter pc in pcs)
        {
            if (pc == null || pc.errorOccured()) return ResourceState.Failed;
        }
        foreach (PxlCharacter pc in pcs)
        {
            if (!pc.isLoadCompleted()) return ResourceState.Loading;
        }
        return ResourceState.Ready;
    }

    internal static AIActor? Spawn(string enemyId, Vector2 position, string? behaviorId, string faction, Map2d? map)
    {
        try
        {
            Map2d? target = map ?? CLAPI.Game.World.CurrentMap;
            if (target == null || target.closed || !ReferenceEquals(target, CLAPI.Game.World.CurrentMap))
                return Fail("The target map is not the current writable map.");
            if (!(target.M2D is NelM2DBase m2d)) return Fail("The target map is not a Nel map.");
            if (string.IsNullOrEmpty(enemyId) || !NDAT.getTypeAndId(enemyId).valid)
                return Fail($"Enemy id '{enemyId}' is not defined.");
            if (!AiFactions.IsDefined(faction)) return Fail($"Faction '{faction}' is not defined.");
            ResourceState resources = PrepareResources(enemyId);
            if (resources == ResourceState.Failed) return Fail($"The resources of '{enemyId}' failed to load.");
            if (resources == ResourceState.Loading)
                return Fail($"The resources of '{enemyId}' are still loading. Call AIAPI.Allies.Prepare(\"{enemyId}\") first and spawn once it returns true.");

            long n = Interlocked.Increment(ref nextKey);
            NelEnemy? enemy = NDAT.createByKey(target, enemyId, "-Ally-" + n + "-");
            if (enemy == null) return Fail($"Enemy '{enemyId}' could not be created.");
            try
            {
                return Setup(target, enemy, enemyId, n, position, behaviorId, faction);
            }
            catch
            {
                Discard(target, enemy);
                throw;
            }
        }
        catch (Exception ex)
        {
            CLAPI.Errors.Report(ex, $"CradleLoader.AI.Allies.Spawn '{enemyId}'");
            return null;
        }
    }

    /// <summary>Sets position, faction and tint, hands the enemy to the vanilla appearance, then attaches the AI. On an exception the caller removes the enemy.</summary>
    static AIActor? Setup(Map2d target, NelEnemy enemy, string enemyId, long n, Vector2 position, string? behaviorId, string faction)
    {
        enemy.smn_xorsp = XX.X.XORSP();
        enemy.key = enemyId + "_ally_" + n;
        Vector3 local = enemy.transform.localPosition;
        local.x = target.map2ux(position.x);
        local.y = target.map2uy(position.y);
        enemy.transform.localPosition = local;

        AiFactions.SetFaction(enemy, faction);
        AiFactions.SetTint(enemy, AiFactions.DefaultTint);
        AiFactions.SetAura(enemy, AiFactions.DefaultAura);

        target.assignMover(enemy);
        enemy.setTo(position.x, position.y);
        enemy.quitSummonAndAppear();
        AiFactions.RefreshSearch(enemy);

        AIActor actor = AIActorRegistry.Attach(enemy)!;
        if (behaviorId != null && !actor.AttachBehavior(behaviorId))
        {
            Discard(target, enemy);
            return Fail($"Behavior '{behaviorId}' could not be attached to ally '{enemyId}'.");
        }
        return actor;
    }

    /// <summary>Removes an enemy whose spawn stopped halfway or whose behavior failed to attach. Each step is guarded separately so one failure does not stop the remaining cleanup.</summary>
    static void Discard(Map2d map, NelEnemy enemy)
    {
        Try(() => AIActorRegistry.Detach(enemy));
        // The override table is keyed by body reference; entries of destructed bodies are only removed when the map closes.
        Try(() => AiFactions.SetFaction(enemy, null));
        Try(() => AiFactions.SetTint(enemy, null));
        Try(() => AiFactions.SetAura(enemy, null));
        Try(() => map.removeMover(enemy));
        Try(() => enemy.destruct());
    }

    static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Plugin.Logger.LogWarning("[CradleLoader.AI] Cleaning up a failed ally spawn: " + ex.Message);
        }
    }

    static AIActor? Fail(string message)
    {
        CLAPI.Errors.Report(new InvalidOperationException(message), "CradleLoader.AI.Allies.Spawn");
        return null;
    }
}

/// <summary>Records the PXLs the game requests for the enemy during <see cref="AiAllySpawner.Prepare"/>, to tell whether resources are loaded.</summary>
[HarmonyPatch(typeof(M2DBase), nameof(M2DBase.loadMaterialPxl),
    new[] { typeof(string), typeof(string), typeof(PxlCharacter), typeof(MTIOneImage), typeof(bool), typeof(bool), typeof(bool) },
    new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Out, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal })]
internal static class Patch_M2DBase_loadMaterialPxl_AllyResources
{
    static void Postfix(ref PxlCharacter PcOut) => AiAllySpawner.OnPxlRequested(PcOut);
}
