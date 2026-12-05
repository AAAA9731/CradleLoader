#nullable enable
using System;
using System.Collections.Generic;
using m2d;

namespace CradleLoader.AI;

/// <summary>
/// 一条替换规则。对象出现时，命中的敌人或原版 NPC 改由行为树接管。
/// <see cref="Dispose"/> 撤销规则：接管它的对象解除行为，恢复原版；其它仍有效的规则会重新尝试接管。
/// </summary>
public sealed class AIReplaceRule : IDisposable
{
    internal AIReplaceRule(string kind, string target, string behaviorId, string owner, int priority, long sequence,
        Func<M2Mover, bool> matches, IReadOnlyDictionary<string, object?>? attributes)
    {
        Kind = kind;
        Target = target;
        BehaviorId = behaviorId;
        Owner = owner;
        Priority = priority;
        Sequence = sequence;
        Matches = matches;
        Attributes = attributes;
    }

    /// <summary>"Enemy" 或 "Npc"。</summary>
    public string Kind { get; }

    /// <summary>敌人为 <c>ENEMYID</c> 的名字，NPC 为 "地图key/NPC key"，谓词规则为 "custom"。</summary>
    public string Target { get; }

    /// <summary>接管时挂上的行为 id。</summary>
    public string BehaviorId { get; }

    /// <summary>登记者的模组名，取不到时为程序集名。</summary>
    public string Owner { get; }

    /// <summary>登记时的优先级，同一对象命中多条规则时比较它。见 <see cref="AIReplaceOptions.Priority"/>。</summary>
    public int Priority { get; }

    /// <summary>累计接管次数。同一对象被别的规则替换后再次被接管，也计一次。</summary>
    public int Matched { get; private set; }

    /// <summary>规则已撤销。撤销后不接管新对象，已接管的对象已恢复原版。</summary>
    public bool IsDisposed { get; private set; }

    internal long Sequence { get; }
    internal Func<M2Mover, bool> Matches { get; }
    internal IReadOnlyDictionary<string, object?>? Attributes { get; }

    internal void CountMatch() => Matched++;

    internal void MarkDisposed() => IsDisposed = true;

    /// <summary>撤销规则。重复调用无效。</summary>
    public void Dispose() => AIReplaceRegistry.Remove(this);
}
