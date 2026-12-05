#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using CradleLoader.API;
using m2d;
using nel;

namespace CradleLoader.AI;

/// <summary>
/// 替换规则的登记与接管。对象出现时由 <see cref="AIReplacePatches"/> 调 <see cref="Consider"/>。
/// 对象只归一条规则：手动挂过行为（<c>ReplaceRule</c> 为空）的不套规则；命中多条时取优先级最大、同级登记最晚的。
/// </summary>
internal static class AIReplaceRegistry
{
    static readonly List<AIReplaceRule> Active = new List<AIReplaceRule>();
    static readonly HashSet<string> WarnedConflicts = new HashSet<string>(StringComparer.Ordinal);
    static long nextSequence;

    internal static IReadOnlyList<AIReplaceRule> Rules => Active.ToArray();

    internal static string OwnerOf(Assembly caller) => Loader.ModulesAPI.ModNameOf(caller) ?? caller.GetName().Name;

    /// <summary>登记一条规则。行为 id 未加载时只记警告，命中时才会失败。</summary>
    internal static AIReplaceRule Register(string kind, string target, string behaviorId, string owner, AIReplaceOptions? options,
        Func<M2Mover, bool> matches)
    {
        if (string.IsNullOrWhiteSpace(behaviorId)) throw new ArgumentException("Behavior id cannot be empty.", nameof(behaviorId));
        options ??= new AIReplaceOptions();
        if (!BehaviorRepository.Contains(behaviorId))
            Plugin.Logger.LogWarning($"[CradleLoader.AI] Replace rule for {target} (owner {owner}): behavior '{behaviorId}' is not loaded.");

        IReadOnlyDictionary<string, object?>? attributes = options.Attributes == null
            ? null
            : new Dictionary<string, object?>(options.Attributes, StringComparer.Ordinal);
        var rule = new AIReplaceRule(kind, target, behaviorId, owner, options.Priority, ++nextSequence, matches, attributes);
        Active.Add(rule);
        if (options.ApplyToExisting) ApplyToExisting(rule);
        return rule;
    }

    /// <summary>撤销规则：解除它接管的对象，再让其它规则重新挑一次。</summary>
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

    /// <summary>对象出现后调用。没有规则、已被手动接管或没有命中的，什么都不做。</summary>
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
        if (!actor.AttachBehavior(rule.BehaviorId, rule.Attributes))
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

    /// <summary>解除一个替换接管：先停行为，再从注册表移除（NPC 还原原版 MovePat）。</summary>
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

    /// <summary>同一组规则只警告一次。</summary>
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

    /// <summary>登记时对当前地图上已有的对象立即挑选。只看当前地图。</summary>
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

    /// <summary>敌人出现后（<c>NelEnemy.appear</c>）调用。</summary>
    internal static void OnEnemyAppear(NelEnemy enemy) => Consider(enemy);

    /// <summary>原版 NPC 出现后（<c>M2EventItem.appear</c>）调用。</summary>
    internal static void OnNpcAppear(M2EventItem item) => Consider(item);
}
