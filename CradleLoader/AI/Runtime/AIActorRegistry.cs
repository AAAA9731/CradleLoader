#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CradleLoader.API;
using m2d;

namespace CradleLoader.AI;

internal static class AIActorRegistry
{
    /// <summary>按引用比较：Unity 对象重载了相等（已销毁的对象与 null 相等），不能拿来当字典键的语义。</summary>
    sealed class ReferenceComparer : IEqualityComparer<M2Attackable>
    {
        public bool Equals(M2Attackable? x, M2Attackable? y) => ReferenceEquals(x, y);
        public int GetHashCode(M2Attackable obj) => RuntimeHelpers.GetHashCode(obj);
    }

    static readonly Dictionary<M2Attackable, AIActor> Actors = new Dictionary<M2Attackable, AIActor>(new ReferenceComparer());
    static readonly Dictionary<string, AINpc> Npcs = new Dictionary<string, AINpc>(StringComparer.Ordinal);
    static bool subscribed;

    /// <summary>
    /// 订阅 <c>MapClosed</c>：原版地图对象重开时复用、角色对象池化，地图一关闭，挂在它上面的 actor/NPC 一律释放，
    /// 免得重开同一张图或池里复用的角色被误认成原来的目标。
    /// </summary>
    internal static void Initialize()
    {
        if (subscribed) return;
        subscribed = true;
        CLAPI.Game.Callbacks.MapClosed += OnMapClosed;
    }

    static void OnMapClosed(object? sender, MapEventArgs data)
    {
        Map2d closed = data.Map;
        foreach (AIActor actor in new List<AIActor>(Actors.Values))
            if (ReferenceEquals(actor.BoundMap, closed)) actor.Release(AbortReason.CharacterDestroyed);
        foreach (AINpc npc in new List<AINpc>(Npcs.Values))
            if (ReferenceEquals(npc.BoundMap, closed)) npc.Release(AbortReason.CharacterDestroyed);
        Sweep();
    }

    internal static AIActor? Attach(M2Attackable? character)
    {
        if (character == null) return null;
        if (Actors.TryGetValue(character, out AIActor existing) && existing.IsValid) return existing;
        var actor = new AIActor(character, CLAPI.Game.World.CurrentMap);
        Actors[character] = actor;
        return actor;
    }

    internal static AIActor? Find(M2Attackable? character)
        => character is not null && Actors.TryGetValue(character, out AIActor actor) && actor.IsValid ? actor : null;

    internal static bool Controls(M2Attackable? character) => Find(character)?.ControlsNativeAI == true;

    internal static AINpc? FindNpc(string instanceKey, Map2d? map)
    {
        if (string.IsNullOrWhiteSpace(instanceKey)) return null;
        if (!Npcs.TryGetValue(instanceKey, out AINpc npc) || !npc.IsValid) return null;
        Map2d? targetMap = map ?? CLAPI.Game.World.CurrentMap;
        return targetMap != null && ReferenceEquals(npc.Map, targetMap) ? npc : null;
    }

    internal static IReadOnlyList<AIActor> GetActors(Map2d? map) => OnMap(Actors.Values, map);

    internal static IReadOnlyList<AINpc> GetNpcs(Map2d? map) => OnMap(Npcs.Values, map);

    /// <summary>筛出仍然有效、且挂在目标地图上的条目；<paramref name="map"/> 省略时用当前地图，没有当前地图则视为空。</summary>
    static IReadOnlyList<T> OnMap<T>(IEnumerable<T> candidates, Map2d? map) where T : AIActor
    {
        var result = new List<T>();
        Map2d? targetMap = map ?? CLAPI.Game.World.CurrentMap;
        if (targetMap == null) return result;
        foreach (T candidate in candidates)
            if (candidate.IsValid && ReferenceEquals(candidate.Map, targetMap)) result.Add(candidate);
        return result;
    }

    internal static bool AddNpc(AINpc npc)
    {
        if (Npcs.ContainsKey(npc.InstanceKey)) return false;
        Npcs.Add(npc.InstanceKey, npc);
        M2Attackable? character = npc.Character;
        if (character != null) Actors[character] = npc;
        return true;
    }

    internal static void RemoveNpc(AINpc npc, M2Attackable character)
    {
        Npcs.Remove(npc.InstanceKey);
        Actors.Remove(character);
    }

    internal static bool Detach(M2Attackable? character)
    {
        if (character is null || !Actors.TryGetValue(character, out AIActor actor) || actor is AINpc) return false;
        Actors.Remove(character);
        actor.Release(AbortReason.Detached);
        return true;
    }

    internal static void Tick(float deltaTime)
    {
        var snapshot = new List<AIActor>(Actors.Values);
        foreach (AIActor actor in snapshot) actor.Tick(deltaTime);
        Sweep();
    }

    internal static void ReloadBehavior(string behaviorId)
    {
        foreach (AIActor actor in new List<AIActor>(Actors.Values)) actor.ReloadBehavior(behaviorId);
    }

    static void Sweep()
    {
        foreach (KeyValuePair<M2Attackable, AIActor> pair in new List<KeyValuePair<M2Attackable, AIActor>>(Actors))
            if (!pair.Value.IsValid) Actors.Remove(pair.Key);
        foreach (KeyValuePair<string, AINpc> pair in new List<KeyValuePair<string, AINpc>>(Npcs))
            if (!pair.Value.IsValid) Npcs.Remove(pair.Key);
    }
}
