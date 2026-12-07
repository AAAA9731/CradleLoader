#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using CradleLoader.API;
using m2d;
using nel;

namespace CradleLoader.AI;

/// <summary>
/// Registration and takeover for replacement rules. <see cref="AIReplacePatches"/> calls <see cref="Consider"/> when an object appears.
/// An object belongs to one rule only: objects with a manually attached behavior (<c>ReplaceRule</c> null) are not subject to rules; with several matches the highest priority wins, and on a tie the latest registered.
/// </summary>
internal static class AIReplaceRegistry
{
    static readonly List<AIReplaceRule> Active = new List<AIReplaceRule>();
    static readonly HashSet<string> WarnedConflicts = new HashSet<string>(StringComparer.Ordinal);
    static long nextSequence;

    internal static IReadOnlyList<AIReplaceRule> Rules => Active.ToArray();

    internal static string OwnerOf(Assembly caller) => Loader.ModulesAPI.ModNameOf(caller) ?? caller.GetName().Name;

    /// <summary>Registers a rule. If the behavior id is not loaded only a warning is logged; it fails only on a match.</summary>
    internal static AIReplaceRule Register(string kind, string target, string behaviorId, string owner, AIReplaceOptions? options,
        Func<M2Mover, bool> matches)
    {
        if (string.IsNullOrWhiteSpace(behaviorId)) throw new ArgumentException("Behavior id cannot be empty.", nameof(behaviorId));
        options ??= new AIReplaceOptions();
        if (!BehaviorRepository.Contains(behaviorId))
            Plugin.Logger.LogWarning($"[CradleLoader.AI] Replace rule for {target} (owner {owner}): behavior '{behaviorId}' is not loaded.");

        IReadOnlyDictionary<string, object?>? parameters = options.Parameters == null
            ? null
            : new Dictionary<string, object?>(options.Parameters, StringComparer.Ordinal);
        var rule = new AIReplaceRule(kind, target, behaviorId, owner, options.Priority, ++nextSequence, matches, parameters);
        Active.Add(rule);
        if (options.ApplyToExisting) ApplyToExisting(rule);
        return rule;
    }

    /// <summary>Revokes a rule: releases the objects it took over, then lets the other rules choose again.</summary>
    internal static void Remove(AIReplaceRule rule)
    {
        if (rule.IsDisposed) return;
        Active.Remove(rule);
        rule.MarkDisposed();
        List<M2Mover> movers = AIActorRegistry.MoversOf(rule);
        foreach (M2Mover mover in movers)
        {
            AIActor? actor = AIActorRegistry.Find(mover);
            if (actor != null) Release(mover, actor);
        }
        foreach (M2Mover mover in movers)
        {
            if (!mover.destructed) Consider(mover);
        }
    }

    /// <summary>Called after an object appears. Does nothing if there are no rules, it was taken over manually, or nothing matches.</summary>
    internal static void Consider(M2Mover mover)
    {
        if (Active.Count == 0 || mover == null || mover.destructed) return;
        AIActor? current = AIActorRegistry.Find(mover);
        if (current != null && current.ReplaceRule == null) return;

        AIReplaceRule? rule = Pick(mover);
        if (rule == null) return;
        if (current != null)
        {
            if (ReferenceEquals(current.ReplaceRule, rule)) return;
            Release(mover, current);
        }
        Takeover(mover, rule);
    }

    static void Takeover(M2Mover mover, AIReplaceRule rule)
    {
        AIActor? actor = mover is M2EventItem item ? AIActorRegistry.AttachNpc(item) : AIActorRegistry.Attach(mover as M2Attackable);
        if (actor == null) return;
        if (!actor.AttachBehavior(rule.BehaviorId, rule.Parameters))
        {
            CLAPI.Errors.Report(new InvalidOperationException(
                $"Replace rule '{rule.Target}' (owner {rule.Owner}): behavior '{rule.BehaviorId}' could not be attached."),
                "CradleLoader.AI replace");
            AIActorRegistry.Detach(mover);
            return;
        }
        actor.ReplaceRule = rule;
        rule.CountMatch();
    }

    /// <summary>Ends a replacement takeover: stops the behavior first, then removes it from the registry (NPCs get their vanilla MovePat back).</summary>
    static void Release(M2Mover mover, AIActor actor)
    {
        if (actor.IsValid) actor.DetachBehavior();
        AIActorRegistry.Detach(mover);
    }

    static AIReplaceRule? Pick(M2Mover mover)
    {
        AIReplaceRule? best = null;
        var matched = new List<AIReplaceRule>();
        foreach (AIReplaceRule rule in Active)
        {
            if (!Matches(rule, mover)) continue;
            matched.Add(rule);
            if (best == null || rule.Priority > best.Priority || (rule.Priority == best.Priority && rule.Sequence > best.Sequence))
                best = rule;
        }
        if (matched.Count > 1) WarnConflict(mover, matched, best!);
        return best;
    }

    static bool Matches(AIReplaceRule rule, M2Mover mover)
    {
        try
        {
            return rule.Matches(mover);
        }
        catch (Exception ex)
        {
            CLAPI.Errors.Report(ex, $"CradleLoader.AI replace predicate (owner {rule.Owner})");
            return false;
        }
    }

    /// <summary>Warns only once per group of rules.</summary>
    static void WarnConflict(M2Mover mover, List<AIReplaceRule> matched, AIReplaceRule winner)
    {
        var sequences = new List<string>();
        foreach (AIReplaceRule rule in matched) sequences.Add(rule.Sequence.ToString());
        if (!WarnedConflicts.Add(string.Join(",", sequences))) return;
        var owners = new List<string>();
        foreach (AIReplaceRule rule in matched) owners.Add($"{rule.Owner} (priority {rule.Priority})");
        Plugin.Logger.LogWarning($"[CradleLoader.AI] Several replace rules match '{mover.key}': {string.Join(", ", owners)}. " +
            $"Using {winner.Owner} '{winner.Target}'.");
    }

    /// <summary>On registration, picks immediately among objects already on the current map. Only the current map is considered.</summary>
    static void ApplyToExisting(AIReplaceRule rule)
    {
        Map2d? map = CLAPI.Game.World.CurrentMap;
        if (map == null || map.closed) return;
        M2Mover?[]? movers = map.getVectorMover();
        if (movers == null) return;
        foreach (M2Mover? mover in movers)
        {
            if (mover == null || mover.destructed || !Matches(rule, mover)) continue;
            Consider(mover);
        }
    }

    /// <summary>Called after an enemy appears (<c>NelEnemy.appear</c>).</summary>
    internal static void OnEnemyAppear(NelEnemy enemy) => Consider(enemy);

    /// <summary>Called after a vanilla NPC appears (<c>M2EventItem.appear</c>).</summary>
    internal static void OnNpcAppear(M2EventItem item) => Consider(item);
}
