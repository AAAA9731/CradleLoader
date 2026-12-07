#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CradleLoader.API;
using m2d;

namespace CradleLoader.AI;

internal static class AIActorRegistry
{
    /// <summary>Compares by reference: Unity objects overload equality (a destroyed object equals null), which is wrong for dictionary keys.</summary>
    sealed class ReferenceComparer<T> : IEqualityComparer<T> where T : class
    {
        public bool Equals(T? x, T? y) => ReferenceEquals(x, y);
        public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
    }

    /// <summary>NPCs are indexed by (map, instance key): instances with the same name can live on different maps.</summary>
    readonly struct NpcKey : IEquatable<NpcKey>
    {
        internal NpcKey(Map2d map, string instanceKey) { Map = map; InstanceKey = instanceKey; }
        internal Map2d Map { get; }
        internal string InstanceKey { get; }
        public bool Equals(NpcKey other) => ReferenceEquals(Map, other.Map) && StringComparer.Ordinal.Equals(InstanceKey, other.InstanceKey);
        public override bool Equals(object? obj) => obj is NpcKey other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(Map), StringComparer.Ordinal.GetHashCode(InstanceKey));
    }

    static readonly Dictionary<M2Mover, AIActor> Actors = new(new ReferenceComparer<M2Mover>());
    static readonly Dictionary<NpcKey, AINpc> Npcs = new();
    static bool subscribed;

    /// <summary>
    /// Subscribes to <c>MapClosed</c>: when a map closes, the actors and NPCs on it are all released so old actors are not mistaken for new objects after reopening.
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
        Sweep();
    }

    internal static AIActor? Attach(M2Attackable? character)
    {
        if (character == null) return null;
        return Find(character) ?? Register(new AIActor(new AttackableBody(character, MapOf(character))), character);
    }

    internal static AIActor? AttachNpc(M2EventItem? item)
    {
        if (item == null) return null;
        return Find(item) ?? Register(new AIActor(new EventItemBody(item, MapOf(item))), item);
    }

    static Map2d? MapOf(M2Mover mover) => mover.Mp ?? CLAPI.Game.World.CurrentMap;

    static AIActor Register(AIActor actor, M2Mover mover)
    {
        Actors[mover] = actor;
        return actor;
    }

    internal static AIActor? Find(M2Mover? mover)
        => mover != null && Actors.TryGetValue(mover, out AIActor actor) && actor.IsValid ? actor : null;

    internal static bool Controls(M2Mover? mover) => Find(mover)?.ControlsNativeAI == true;

    internal static AINpc? FindNpc(string instanceKey, Map2d? map)
    {
        if (string.IsNullOrWhiteSpace(instanceKey)) return null;
        Map2d? targetMap = map ?? CLAPI.Game.World.CurrentMap;
        if (targetMap == null) return null;
        return Npcs.TryGetValue(new NpcKey(targetMap, instanceKey), out AINpc npc) && npc.IsValid ? npc : null;
    }

    internal static IReadOnlyList<AIActor> GetActors(Map2d? map) => OnMap(Actors.Values, map);

    internal static IReadOnlyList<AINpc> GetNpcs(Map2d? map) => OnMap(Npcs.Values, map);

    /// <summary>Filters entries that are still valid and on the target map; <paramref name="map"/> defaults to the current map, and with no current map the result is empty.</summary>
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
        Map2d? map = npc.BoundMap;
        if (map == null) return false;
        var key = new NpcKey(map, npc.InstanceKey);
        if (Npcs.ContainsKey(key)) return false;
        Npcs.Add(key, npc);
        Actors[npc.Mover] = npc;
        return true;
    }

    internal static void RemoveNpc(AINpc npc)
    {
        if (npc.BoundMap != null) Npcs.Remove(new NpcKey(npc.BoundMap, npc.InstanceKey));
        Actors.Remove(npc.Mover);
    }

    /// <summary>Bodies of actors taken over by replacement rules.</summary>
    internal static List<M2Mover> MoversOf(AIReplaceRule rule)
    {
        var result = new List<M2Mover>();
        foreach (KeyValuePair<M2Mover, AIActor> pair in Actors)
            if (ReferenceEquals(pair.Value.ReplaceRule, rule)) result.Add(pair.Key);
        return result;
    }

    internal static bool Detach(M2Mover? mover)
    {
        if (mover is null || !Actors.TryGetValue(mover, out AIActor actor) || actor is AINpc) return false;
        Actors.Remove(mover);
        actor.Release(AbortReason.Detached);
        return true;
    }

    /// <summary>Entry of the host runPre postfix: hosts without a behavior return immediately.</summary>
    internal static void StepHost(M2Mover host, long pass)
    {
        if (Actors.TryGetValue(host, out AIActor actor)) actor.StepFromHost(pass);
    }

    internal static void ReloadBehavior(string behaviorId)
    {
        foreach (AIActor actor in new List<AIActor>(Actors.Values)) actor.ReloadBehavior(behaviorId);
    }

    static void Sweep()
    {
        foreach (KeyValuePair<M2Mover, AIActor> pair in new List<KeyValuePair<M2Mover, AIActor>>(Actors))
            if (!pair.Value.IsValid) Actors.Remove(pair.Key);
        foreach (KeyValuePair<NpcKey, AINpc> pair in new List<KeyValuePair<NpcKey, AINpc>>(Npcs))
            if (!pair.Value.IsValid) Npcs.Remove(pair.Key);
    }
}
