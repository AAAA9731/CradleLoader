#nullable enable
using System;
using System.Collections.Generic;
using CradleLoader.API;
using m2d;
using UnityEngine;

namespace CradleLoader.AI;

/// <summary>A request to spawn an NPC, passed to <see cref="AIAPI.Npcs.Spawn(NpcSpawnRequest)"/>.</summary>
public sealed class NpcSpawnRequest
{
    readonly Dictionary<string, object?> behaviorParameters = new Dictionary<string, object?>(StringComparer.Ordinal);

    NpcSpawnRequest(string definitionId, Map2d map, Vector2? position, string? anchorKey)
    {
        if (string.IsNullOrWhiteSpace(definitionId)) throw new ArgumentException("Definition id cannot be empty.", nameof(definitionId));
        Map = map ?? throw new ArgumentNullException(nameof(map));
        if (anchorKey != null && string.IsNullOrWhiteSpace(anchorKey)) throw new ArgumentException("Anchor key cannot be empty.", nameof(anchorKey));
        DefinitionId = definitionId;
        Position = position;
        AnchorKey = anchorKey;
    }

    /// <summary>Creates a request to spawn at <paramref name="position"/> (map coordinates, tiles).</summary>
    public static NpcSpawnRequest At(string definitionId, Map2d map, Vector2 position)
        => new NpcSpawnRequest(definitionId, map, position, null);

    /// <summary>Creates a request to spawn on the named anchor (label point) <paramref name="anchorKey"/>; whether the anchor exists is only checked at spawn time.</summary>
    public static NpcSpawnRequest AtAnchor(string definitionId, Map2d map, string anchorKey)
        => new NpcSpawnRequest(definitionId, map, null, anchorKey);

    /// <summary>NPC definition id: the <c>Id</c> of a <c>.cnpc</c>, or a built-in one such as <c>custom.basic</c>.</summary>
    public string DefinitionId { get; }
    /// <summary>The map to spawn on; it must be the current map at spawn time.</summary>
    public Map2d Map { get; }
    /// <summary>Spawn position (map coordinates, tiles); <c>null</c> when created with <see cref="AtAnchor"/>.</summary>
    public Vector2? Position { get; }
    /// <summary>Name of the anchor to spawn at; <c>null</c> when created with <see cref="At"/>.</summary>
    public string? AnchorKey { get; }
    /// <summary>The given instance key, unique within a map; with <c>null</c> one is assigned at spawn (in the form <c>definitionId#number</c>).</summary>
    public string? InstanceKey { get; private set; }
    /// <summary>Facing after spawning; with <c>null</c> the body's default facing is kept.</summary>
    public GameFacing? Facing { get; private set; }
    /// <summary>Id of the behavior to attach after spawning; with <c>null</c> the <c>.cnpc</c>'s <c>DefaultBehavior</c> is used, and if that is missing too, none is attached.</summary>
    public string? BehaviorId { get; private set; }
    /// <summary>Faction override set at spawn, which must be registered; with <c>null</c> the definition's default faction is used.</summary>
    public string? Faction { get; private set; }
    /// <summary>Parameter overrides passed when attaching the behavior; see <see cref="WithBehaviorParameter{T}(string, T)"/>.</summary>
    public IReadOnlyDictionary<string, object?> BehaviorParameters => behaviorParameters;

    /// <summary>Sets the instance key; returns itself.</summary>
    public NpcSpawnRequest WithKey(string instanceKey)
    {
        if (string.IsNullOrWhiteSpace(instanceKey)) throw new ArgumentException("Instance key cannot be empty.", nameof(instanceKey));
        InstanceKey = instanceKey;
        return this;
    }

    internal void ClearKey() => InstanceKey = null;

    /// <summary>Sets the facing after spawning; returns itself.</summary>
    public NpcSpawnRequest WithFacing(GameFacing facing) { Facing = facing; return this; }

    /// <summary>Sets the behavior to attach after spawning, instead of the definition's default; returns itself.</summary>
    public NpcSpawnRequest WithBehavior(string behaviorId)
    {
        if (string.IsNullOrWhiteSpace(behaviorId)) throw new ArgumentException("Behavior id cannot be empty.", nameof(behaviorId));
        BehaviorId = behaviorId;
        return this;
    }

    /// <summary>Adds a behavior parameter override, replacing an earlier one with the same name; returns itself.</summary>
    public NpcSpawnRequest WithBehaviorParameter<T>(string key, T value)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("Behavior parameter key cannot be empty.", nameof(key));
        if (!BehaviorValues.IsSupported(value)) throw new ArgumentException("The behavior parameter value is not a supported scalar or Core value object.", nameof(value));
        behaviorParameters[key] = value;
        return this;
    }

    /// <summary>Sets a faction override; returns itself.</summary>
    public NpcSpawnRequest WithFaction(string faction)
    {
        if (string.IsNullOrWhiteSpace(faction)) throw new ArgumentException("Faction cannot be empty.", nameof(faction));
        if (!AiFactions.IsValidId(faction)) throw new ArgumentException("Faction id must be 1-64 characters of a-z, 0-9, '_' or '.': " + faction, nameof(faction));
        Faction = faction;
        return this;
    }
}
