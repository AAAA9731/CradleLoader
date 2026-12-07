#nullable enable
using System;
using System.Collections.Generic;
using CradleLoader.API;
using m2d;
using UnityEngine;

namespace CradleLoader.AI;

/// <summary>NPC 的生成请求，交给 <see cref="AIAPI.Npcs.Spawn(NpcSpawnRequest)"/>。</summary>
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

    /// <summary>创建一个生成在 <paramref name="position"/>（地图坐标，单位格）的请求。</summary>
    public static NpcSpawnRequest At(string definitionId, Map2d map, Vector2 position)
        => new NpcSpawnRequest(definitionId, map, position, null);

    /// <summary>创建一个生成在具名锚点（标签点）<paramref name="anchorKey"/> 上的请求；锚点是否存在到生成时才查。</summary>
    public static NpcSpawnRequest AtAnchor(string definitionId, Map2d map, string anchorKey)
        => new NpcSpawnRequest(definitionId, map, null, anchorKey);

    /// <summary>NPC 定义 id：<c>.cnpc</c> 的 <c>Id</c>，或内置的 <c>custom.basic</c> 等。</summary>
    public string DefinitionId { get; }
    /// <summary>生成到的地图；生成时必须是当前地图。</summary>
    public Map2d Map { get; }
    /// <summary>生成位置（地图坐标，单位格）；用 <see cref="AtAnchor"/> 创建时为 <c>null</c>。</summary>
    public Vector2? Position { get; }
    /// <summary>生成到的锚点名；用 <see cref="At"/> 创建时为 <c>null</c>。</summary>
    public string? AnchorKey { get; }
    /// <summary>指定的实例 key，在一张地图内须唯一；为 <c>null</c> 时生成时自动分配（形如 <c>定义id#序号</c>）。</summary>
    public string? InstanceKey { get; private set; }
    /// <summary>生成后的朝向；为 <c>null</c> 时保持躯体默认朝向。</summary>
    public GameFacing? Facing { get; private set; }
    /// <summary>生成后挂上的行为 id；为 <c>null</c> 时用 <c>.cnpc</c> 的 <c>DefaultBehavior</c>，也没有则不挂。</summary>
    public string? BehaviorId { get; private set; }
    /// <summary>生成时设的阵营覆盖，须已登记；为 <c>null</c> 时用定义的默认阵营。</summary>
    public string? Faction { get; private set; }
    /// <summary>挂行为时传的参数覆盖值，见 <see cref="WithBehaviorParameter{T}(string, T)"/>。</summary>
    public IReadOnlyDictionary<string, object?> BehaviorParameters => behaviorParameters;

    /// <summary>指定实例 key，返回自身。</summary>
    public NpcSpawnRequest WithKey(string instanceKey)
    {
        if (string.IsNullOrWhiteSpace(instanceKey)) throw new ArgumentException("Instance key cannot be empty.", nameof(instanceKey));
        InstanceKey = instanceKey;
        return this;
    }

    internal void ClearKey() => InstanceKey = null;

    /// <summary>指定生成后的朝向，返回自身。</summary>
    public NpcSpawnRequest WithFacing(GameFacing facing) { Facing = facing; return this; }

    /// <summary>指定生成后挂上的行为，代替定义里的默认行为，返回自身。</summary>
    public NpcSpawnRequest WithBehavior(string behaviorId)
    {
        if (string.IsNullOrWhiteSpace(behaviorId)) throw new ArgumentException("Behavior id cannot be empty.", nameof(behaviorId));
        BehaviorId = behaviorId;
        return this;
    }

    /// <summary>添加一个行为参数覆盖值，同名覆盖前一次，返回自身。</summary>
    public NpcSpawnRequest WithBehaviorParameter<T>(string key, T value)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("Behavior parameter key cannot be empty.", nameof(key));
        if (!BehaviorValues.IsSupported(value)) throw new ArgumentException("The behavior parameter value is not a supported scalar or Core value object.", nameof(value));
        behaviorParameters[key] = value;
        return this;
    }

    /// <summary>指定阵营覆盖，返回自身。</summary>
    public NpcSpawnRequest WithFaction(string faction)
    {
        if (string.IsNullOrWhiteSpace(faction)) throw new ArgumentException("Faction cannot be empty.", nameof(faction));
        if (!AiFactions.IsValidId(faction)) throw new ArgumentException("Faction id must be 1-64 characters of a-z, 0-9, '_' or '.': " + faction, nameof(faction));
        Faction = faction;
        return this;
    }
}
