#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using m2d;
using UnityEngine;

namespace CradleLoader.AI;

internal sealed class NpcSpawnResult
{
    internal NpcSpawnResult(M2Attackable character, Action despawn, Action<bool>? setVisible = null,
        string? defaultBehavior = null, string? defaultFaction = null)
    {
        Character = character;
        Despawn = despawn;
        SetVisible = setVisible;
        DefaultBehavior = defaultBehavior;
        DefaultFaction = defaultFaction;
    }
    internal M2Attackable Character { get; }
    internal Action Despawn { get; }
    internal Action<bool>? SetVisible { get; }
    internal string? DefaultBehavior { get; }
    internal string? DefaultFaction { get; }
}

internal interface INpcBodyProvider
{
    bool CanSpawn(string definitionId);
    NpcSpawnResult? Spawn(NpcSpawnRequest request, Vector2 position);
}

internal static class NpcSpawner
{
    static readonly List<INpcBodyProvider> Providers = new List<INpcBodyProvider>
    {
        new CnpcNpcProvider(),
        new CustomNpcProvider(),
        new ScriptedNoelNpcProvider(),
        new CityCasterNpcProvider(),
    };
    static long nextKey;

    internal static AINpc? Spawn(NpcSpawnRequest request)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (request.Map.closed || !ReferenceEquals(request.Map, CLAPI.Game.World.CurrentMap))
            return Fail("The target map is not the current writable map.");
        if (request.AnchorKey != null && request.Map.getLabelPoint(request.AnchorKey) == null)
            return Fail($"Map anchor '{request.AnchorKey}' does not exist.");

        string key = request.InstanceKey ?? $"{request.DefinitionId}#{Interlocked.Increment(ref nextKey)}";
        if (AIActorRegistry.FindNpc(key, request.Map) != null) return Fail($"NPC instance key '{key}' is already in use.");
        if (request.InstanceKey != null) return SpawnWithKey(request, key);

        // No key given: providers read the key from the request, so it is written in temporarily during spawning and restored afterwards; the same request can be reused and gets a new key each time.
        request.WithKey(key);
        try
        {
            return SpawnWithKey(request, key);
        }
        finally
        {
            request.ClearKey();
        }
    }

    static AINpc? SpawnWithKey(NpcSpawnRequest request, string key)
    {
        INpcBodyProvider? provider = Providers.Find(x => x.CanSpawn(request.DefinitionId));
        if (provider == null) return Fail($"NPC definition '{request.DefinitionId}' is not registered.");
        if (request.Faction != null && !AiFactions.IsDefined(request.Faction))
            return Fail($"Faction '{request.Faction}' is not defined. Call Factions.Define first.");

        NpcSpawnResult? result = null;
        AINpc? npc = null;
        try
        {
            result = provider.Spawn(request, request.Position ?? Vector2.zero);
            if (result == null || result.Character == null) return Fail($"NPC definition '{request.DefinitionId}' could not be created.");
            if (request.Faction != null) AiFactions.SetFaction(result.Character, request.Faction);
            var added = new AINpc(new AttackableBody(result.Character, request.Map), key,
                result.DefaultFaction, result.Despawn, result.SetVisible);
            if (!AIActorRegistry.AddNpc(added)) throw new InvalidOperationException($"NPC instance key '{key}' is already in use.");
            npc = added;
            if (request.AnchorKey != null && !npc.MoveToAnchor(request.AnchorKey)) { npc.Despawn(); return Fail($"NPC could not be moved to anchor '{request.AnchorKey}'."); }
            if (request.Facing.HasValue) npc.SetFacing(request.Facing.Value, true);
            string? behaviorId = request.BehaviorId ?? result.DefaultBehavior;
            if (behaviorId != null && !npc.AttachBehavior(behaviorId, request.BehaviorParameters))
            {
                npc.Despawn();
                return Fail($"Behavior '{behaviorId}' could not be attached to NPC '{key}'.");
            }
            return npc;
        }
        catch (Exception ex)
        {
            CLAPI.Errors.Report(ex, $"CradleLoader.AI spawn '{request.DefinitionId}'");
            Rollback(result, npc);
            return null;
        }
    }

    /// <summary>
    /// Spawning failed midway: a registered NPC is removed from the registry and released, and a body already placed on the map is removed with the provider's Despawn.
    /// Each step is guarded separately, so an exception in one does not affect the other.
    /// </summary>
    static void Rollback(NpcSpawnResult? result, AINpc? npc)
    {
        if (npc != null)
        {
            try
            {
                AIActorRegistry.RemoveNpc(npc);
                npc.Release(AbortReason.Despawned);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, $"CradleLoader.AI spawn rollback '{npc.InstanceKey}'");
            }
        }
        if (result == null) return;
        try
        {
            result.Despawn();
        }
        catch (Exception ex)
        {
            CLAPI.Errors.Report(ex, "CradleLoader.AI spawn rollback body");
        }
    }

    static AINpc? Fail(string message)
    {
        CLAPI.Errors.Report(new InvalidOperationException(message), "CradleLoader.AI.Npcs.Spawn");
        return null;
    }
}
