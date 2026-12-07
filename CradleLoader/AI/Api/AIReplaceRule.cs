#nullable enable
using System;
using System.Collections.Generic;
using m2d;

namespace CradleLoader.AI;

/// <summary>
/// A replacement rule. When an object appears, matching enemies or vanilla NPCs are taken over by a behavior tree.
/// <see cref="Dispose"/> revokes the rule: objects it took over lose the behavior and return to vanilla; other rules still in effect try to take them over again.
/// </summary>
public sealed class AIReplaceRule : IDisposable
{
    internal AIReplaceRule(string kind, string target, string behaviorId, string owner, int priority, long sequence,
        Func<M2Mover, bool> matches, IReadOnlyDictionary<string, object?>? parameters)
    {
        Kind = kind;
        Target = target;
        BehaviorId = behaviorId;
        Owner = owner;
        Priority = priority;
        Sequence = sequence;
        Matches = matches;
        Parameters = parameters;
    }

    /// <summary>"Enemy" or "Npc".</summary>
    public string Kind { get; }

    /// <summary>The <c>ENEMYID</c> name for enemies, "map key/NPC key" for NPCs, and "custom" for predicate rules.</summary>
    public string Target { get; }

    /// <summary>Id of the behavior attached on takeover.</summary>
    public string BehaviorId { get; }

    /// <summary>Name of the registering mod; the assembly name if unavailable.</summary>
    public string Owner { get; }

    /// <summary>Priority at registration, compared when an object matches several rules. See <see cref="AIReplaceOptions.Priority"/>.</summary>
    public int Priority { get; }

    /// <summary>Total number of takeovers. An object taken over again after being replaced by another rule also counts.</summary>
    public int Matched { get; private set; }

    /// <summary>The rule has been revoked. A revoked rule takes over no new objects, and the objects it took over are back to vanilla.</summary>
    public bool IsDisposed { get; private set; }

    internal long Sequence { get; }
    internal Func<M2Mover, bool> Matches { get; }
    internal IReadOnlyDictionary<string, object?>? Parameters { get; }

    internal void CountMatch() => Matched++;

    internal void MarkDisposed() => IsDisposed = true;

    /// <summary>Revokes the rule. Calling it again has no effect.</summary>
    public void Dispose() => AIReplaceRegistry.Remove(this);
}
