#nullable enable
using System;
using System.Collections.Generic;
using CradleLoader.API;
using m2d;

namespace CradleLoader.AI;

/// <summary>行为树节点一次 Tick 的结果。</summary>
public enum NodeStatus
{
    /// <summary>成功结束。</summary>
    Success,
    /// <summary>失败结束。</summary>
    Failure,
    /// <summary>还没结束，下一次 Tick 接着运行。</summary>
    Running,
}

/// <summary>行为（或正在运行的节点）被中止的原因。</summary>
public enum AbortReason
{
    /// <summary>挂了新行为，旧行为被替换。</summary>
    Replaced,
    /// <summary>行为被卸下，或 actor 被解除。</summary>
    Detached,
    /// <summary>NPC 被撤除。</summary>
    Despawned,
    /// <summary>躯体所在的地图关闭，actor 被释放。</summary>
    CharacterDestroyed,
    /// <summary><c>.cai</c> 热重载，用新版本重建行为。</summary>
    ConfigReload,
    /// <summary>行为被停用（含抛异常后自动停用），或组合节点切换分支时中止没跑完的子节点。</summary>
    NativeStateChanged,
    /// <summary>预留：目前没有代码以这个原因中止。</summary>
    Shutdown,
}

internal sealed class BehaviorContext
{
    internal BehaviorContext(AIActor actor, Dictionary<string, object?> parameters, int seed)
    {
        Actor = actor;
        Parameters = parameters;
        Random = new Random(seed);
    }

    internal AIActor Actor { get; }
    internal Dictionary<string, object?> Parameters { get; }
    internal Random Random { get; }
    internal double Time { get; set; }
    /// <summary>由 <see cref="BehaviorRuntime"/> 在每次 Tick 前自增，首次 Tick 时为 1。</summary>
    internal long TickIndex { get; set; }
}

/// <summary>行为节点共用的距离判定。用平方比较，免去开方；<c>range</c> 由调用方按各自语义夹取。</summary>
internal static class BehaviorGeometry
{
    internal static bool WithinRange(AIActor actor, M2Attackable target, double range)
    {
        double dx = target.x - actor.X;
        double dy = target.y - actor.Y;
        return dx * dx + dy * dy <= range * range;
    }
}

internal abstract class BehaviorNode
{
    protected BehaviorNode(string id) { Id = id; }
    internal string Id { get; }
    /// <summary>对应 CaiNode.Type，编译器创建节点后设置。</summary>
    internal string TypeName { get; set; } = string.Empty;
    /// <summary>最近一次 Tick 的结果，从未 Tick 时为 null。</summary>
    internal NodeStatus? LastStatus { get; private set; }
    /// <summary>最近一次 Tick 时的 <see cref="BehaviorContext.TickIndex"/>，从未 Tick 时为 -1。</summary>
    internal long LastTickIndex { get; private set; } = -1;
    /// <summary>调试面板遍历的子节点：叶子为空，组合节点返回全部子节点，装饰节点返回唯一的子节点。</summary>
    internal virtual IReadOnlyList<BehaviorNode> DebugChildren => Array.Empty<BehaviorNode>();

    /// <summary>父节点经此调用子节点，结果记入 LastStatus 供调试面板显示。</summary>
    internal NodeStatus Tick(BehaviorContext context)
    {
        NodeStatus status = OnTick(context);
        LastStatus = status;
        LastTickIndex = context.TickIndex;
        return status;
    }

    internal abstract NodeStatus OnTick(BehaviorContext context);
    internal virtual void Abort(BehaviorContext context, AbortReason reason) { }
}

internal abstract class CompositeNode : BehaviorNode
{
    protected CompositeNode(string id, IReadOnlyList<BehaviorNode> children) : base(id) { Children = children; }
    protected IReadOnlyList<BehaviorNode> Children { get; }
    internal override IReadOnlyList<BehaviorNode> DebugChildren => Children;
    internal override void Abort(BehaviorContext context, AbortReason reason)
    {
        foreach (BehaviorNode child in Children) child.Abort(context, reason);
    }
}

internal sealed class SequenceNode : CompositeNode
{
    int index;
    internal SequenceNode(string id, IReadOnlyList<BehaviorNode> children) : base(id, children) { }
    internal override NodeStatus OnTick(BehaviorContext context)
    {
        while (index < Children.Count)
        {
            NodeStatus status = Children[index].Tick(context);
            if (status == NodeStatus.Success) { index++; continue; }
            if (status == NodeStatus.Failure) index = 0;
            return status;
        }
        index = 0;
        return NodeStatus.Success;
    }
    internal override void Abort(BehaviorContext context, AbortReason reason) { base.Abort(context, reason); index = 0; }
}

internal sealed class FallbackNode : CompositeNode
{
    int index;
    internal FallbackNode(string id, IReadOnlyList<BehaviorNode> children) : base(id, children) { }
    internal override NodeStatus OnTick(BehaviorContext context)
    {
        while (index < Children.Count)
        {
            NodeStatus status = Children[index].Tick(context);
            if (status == NodeStatus.Failure) { index++; continue; }
            if (status == NodeStatus.Success) index = 0;
            return status;
        }
        index = 0;
        return NodeStatus.Failure;
    }
    internal override void Abort(BehaviorContext context, AbortReason reason) { base.Abort(context, reason); index = 0; }
}

internal sealed class ReactiveNode : CompositeNode
{
    readonly bool sequence;
    // 上一次返回 Running 的子节点下标，没有则为 -1。同一时刻最多只有一个子节点处于 Running。
    int running = -1;
    internal ReactiveNode(string id, IReadOnlyList<BehaviorNode> children, bool sequence) : base(id, children) { this.sequence = sequence; }
    internal override NodeStatus OnTick(BehaviorContext context)
    {
        for (int i = 0; i < Children.Count; i++)
        {
            NodeStatus status = Children[i].Tick(context);
            bool passes = sequence ? status == NodeStatus.Success : status == NodeStatus.Failure;
            if (passes) continue;
            // 本轮在 i 处结束，排在 i 之后的旧运行子节点不会再被 Tick，需要中止。
            if (running > i) Children[running].Abort(context, AbortReason.NativeStateChanged);
            running = status == NodeStatus.Running ? i : -1;
            return status;
        }
        running = -1;
        return sequence ? NodeStatus.Success : NodeStatus.Failure;
    }
    internal override void Abort(BehaviorContext context, AbortReason reason)
    {
        base.Abort(context, reason);
        running = -1;
    }
}

/// <summary>Parallel 的一条策略：One 表示任一子节点满足即可，All 表示全部子节点满足。</summary>
internal enum ParallelThreshold
{
    All,
    One,
}

internal sealed class ParallelNode : CompositeNode
{
    readonly ParallelThreshold success;
    readonly ParallelThreshold failure;
    // 子节点本次运行中已结束的结果，null 表示尚未结束。结束后不再 Tick，直到 Parallel 结束或被中止。
    readonly NodeStatus?[] results;

    internal ParallelNode(string id, IReadOnlyList<BehaviorNode> children, ParallelThreshold success, ParallelThreshold failure) : base(id, children)
    {
        this.success = success;
        this.failure = failure;
        results = new NodeStatus?[children.Count];
    }

    internal override NodeStatus OnTick(BehaviorContext context)
    {
        if (Children.Count == 0) return NodeStatus.Success;
        bool pending = false;
        for (int i = 0; i < Children.Count; i++)
        {
            if (results[i] == null)
            {
                NodeStatus status = Children[i].Tick(context);
                if (status == NodeStatus.Running)
                {
                    pending = true;
                    continue;
                }
                results[i] = status;
            }

            NodeStatus? decided = Decide();
            if (decided != null) return Finish(context, decided.Value);
        }
        return pending ? NodeStatus.Running : Finish(context, NodeStatus.Failure);
    }

    internal override void Abort(BehaviorContext context, AbortReason reason)
    {
        base.Abort(context, reason);
        Array.Clear(results, 0, results.Length);
    }

    /// <summary>按策略判定；失败条件先于成功条件检查。返回 null 表示尚未满足任何条件。</summary>
    NodeStatus? Decide()
    {
        int succeeded = 0;
        int failed = 0;
        for (int i = 0; i < results.Length; i++)
        {
            if (results[i] == NodeStatus.Success) succeeded++;
            else if (results[i] == NodeStatus.Failure) failed++;
        }
        if (failed > 0 && (failure == ParallelThreshold.One || failed == results.Length)) return NodeStatus.Failure;
        if (succeeded > 0 && (success == ParallelThreshold.One || succeeded == results.Length)) return NodeStatus.Success;
        return null;
    }

    /// <summary>结束时中止仍在运行的子节点，并清空本次结果。</summary>
    NodeStatus Finish(BehaviorContext context, NodeStatus status)
    {
        for (int i = 0; i < Children.Count; i++)
            if (results[i] == null) Children[i].Abort(context, AbortReason.NativeStateChanged);
        Array.Clear(results, 0, results.Length);
        return status;
    }
}

internal sealed class InverterNode : BehaviorNode
{
    readonly BehaviorNode child;
    internal InverterNode(string id, BehaviorNode child) : base(id) { this.child = child; }
    internal override IReadOnlyList<BehaviorNode> DebugChildren => new[] { child };
    internal override NodeStatus OnTick(BehaviorContext context) => child.Tick(context) switch
    {
        NodeStatus.Success => NodeStatus.Failure,
        NodeStatus.Failure => NodeStatus.Success,
        NodeStatus status => status,
    };
    internal override void Abort(BehaviorContext context, AbortReason reason) => child.Abort(context, reason);
}

internal sealed class SucceederNode : BehaviorNode
{
    readonly BehaviorNode child;
    internal SucceederNode(string id, BehaviorNode child) : base(id) { this.child = child; }
    internal override IReadOnlyList<BehaviorNode> DebugChildren => new[] { child };
    internal override NodeStatus OnTick(BehaviorContext context)
    {
        NodeStatus status = child.Tick(context);
        return status == NodeStatus.Failure ? NodeStatus.Success : status;
    }
    internal override void Abort(BehaviorContext context, AbortReason reason) => child.Abort(context, reason);
}

internal sealed class TimedDecoratorNode : BehaviorNode
{
    readonly BehaviorNode child;
    readonly Func<BehaviorContext, double> seconds;
    readonly bool cooldown;
    double started = -1;
    double readyAt;
    internal TimedDecoratorNode(string id, BehaviorNode child, Func<BehaviorContext, double> seconds, bool cooldown) : base(id)
    { this.child = child; this.seconds = seconds; this.cooldown = cooldown; }
    internal override IReadOnlyList<BehaviorNode> DebugChildren => new[] { child };
    internal override NodeStatus OnTick(BehaviorContext context)
    {
        if (cooldown && context.Time < readyAt) return NodeStatus.Failure;
        if (started < 0) started = context.Time;
        NodeStatus status = child.Tick(context);
        if (!cooldown && status == NodeStatus.Running && context.Time - started >= Math.Max(0, seconds(context)))
        {
            child.Abort(context, AbortReason.NativeStateChanged);
            started = -1;
            return NodeStatus.Failure;
        }
        if (status == NodeStatus.Success || status == NodeStatus.Failure)
        {
            started = -1;
            if (cooldown) readyAt = context.Time + Math.Max(0, seconds(context));
        }
        return status;
    }
    internal override void Abort(BehaviorContext context, AbortReason reason) { child.Abort(context, reason); started = -1; }
}

internal sealed class RepeatNode : BehaviorNode
{
    readonly BehaviorNode child;
    readonly Func<BehaviorContext, int> count;
    int completed;
    internal RepeatNode(string id, BehaviorNode child, Func<BehaviorContext, int> count) : base(id) { this.child = child; this.count = count; }
    internal override IReadOnlyList<BehaviorNode> DebugChildren => new[] { child };
    internal override NodeStatus OnTick(BehaviorContext context)
    {
        int limit = count(context);
        if (limit == 0) return NodeStatus.Success;
        NodeStatus status = child.Tick(context);
        if (status == NodeStatus.Failure) { completed = 0; return status; }
        if (status == NodeStatus.Success && (limit < 0 || ++completed < limit)) return NodeStatus.Running;
        if (status == NodeStatus.Success) completed = 0;
        return status;
    }
    internal override void Abort(BehaviorContext context, AbortReason reason) { child.Abort(context, reason); completed = 0; }
}

internal sealed class ChanceNode : BehaviorNode
{
    readonly BehaviorNode child;
    readonly Func<BehaviorContext, double> probability;
    bool? accepted;
    internal ChanceNode(string id, BehaviorNode child, Func<BehaviorContext, double> probability) : base(id)
    { this.child = child; this.probability = probability; }
    internal override IReadOnlyList<BehaviorNode> DebugChildren => new[] { child };
    internal override NodeStatus OnTick(BehaviorContext context)
    {
        accepted ??= context.Random.NextDouble() <= Math.Max(0, Math.Min(1, probability(context)));
        if (!accepted.Value) { accepted = null; return NodeStatus.Failure; }
        NodeStatus status = child.Tick(context);
        if (status == NodeStatus.Success || status == NodeStatus.Failure) accepted = null;
        return status;
    }
    internal override void Abort(BehaviorContext context, AbortReason reason) { child.Abort(context, reason); accepted = null; }
}

internal sealed class WeightedSelectorNode : CompositeNode
{
    // 权重的前缀和。权重为 0 的子节点与前一项相同，因此不会被抽中。weights 为 null 时每项权重为 1。
    readonly double[] cumulative;
    readonly double total;
    int selected = -1;

    internal WeightedSelectorNode(string id, IReadOnlyList<BehaviorNode> children, double[]? weights) : base(id, children)
    {
        cumulative = new double[children.Count];
        double sum = 0;
        for (int i = 0; i < cumulative.Length; i++)
        {
            sum += weights == null ? 1 : Math.Max(0, weights[i]);
            cumulative[i] = sum;
        }
        total = sum;
    }

    internal override NodeStatus OnTick(BehaviorContext context)
    {
        if (Children.Count == 0) return NodeStatus.Failure;
        if (selected < 0) selected = Pick(context);
        if (selected < 0) return NodeStatus.Failure;
        NodeStatus status = Children[selected].Tick(context);
        if (status == NodeStatus.Success || status == NodeStatus.Failure) selected = -1;
        return status;
    }

    internal override void Abort(BehaviorContext context, AbortReason reason) { base.Abort(context, reason); selected = -1; }

    /// <summary>按权重抽取一个下标；全部权重为 0 时返回 -1。</summary>
    int Pick(BehaviorContext context)
    {
        if (total <= 0) return -1;
        double roll = context.Random.NextDouble() * total;
        for (int i = 0; i < cumulative.Length; i++)
            if (roll < cumulative[i]) return i;
        return -1;
    }
}

internal sealed class DelegateNode : BehaviorNode
{
    readonly Func<BehaviorContext, NodeStatus> tick;
    internal DelegateNode(string id, Func<BehaviorContext, NodeStatus> tick) : base(id) { this.tick = tick; }
    internal override NodeStatus OnTick(BehaviorContext context) => tick(context);
}

internal sealed class WaitNode : BehaviorNode
{
    readonly Func<BehaviorContext, double> seconds;
    double started = -1;
    internal WaitNode(string id, Func<BehaviorContext, double> seconds) : base(id) { this.seconds = seconds; }
    internal override NodeStatus OnTick(BehaviorContext context)
    {
        if (started < 0) started = context.Time;
        if (context.Time - started < Math.Max(0, seconds(context))) return NodeStatus.Running;
        started = -1;
        return NodeStatus.Success;
    }
    internal override void Abort(BehaviorContext context, AbortReason reason) { started = -1; }
}

internal sealed class MoveToTargetNode : BehaviorNode
{
    readonly Func<BehaviorContext, double> speed;
    readonly Func<BehaviorContext, double> stopDistance;
    internal MoveToTargetNode(string id, Func<BehaviorContext, double> speed, Func<BehaviorContext, double> stopDistance) : base(id)
    { this.speed = speed; this.stopDistance = stopDistance; }
    internal override NodeStatus OnTick(BehaviorContext context)
    {
        M2Attackable? target = context.Actor.Target;
        if (target == null) return NodeStatus.Failure;
        double dx = target.x - context.Actor.X;
        double dy = target.y - context.Actor.Y;
        if (Math.Sqrt(dx * dx + dy * dy) <= Math.Max(0, stopDistance(context)))
        {
            context.Actor.SetVelocity(new UnityEngine.Vector2(0, context.Actor.VelocityY));
            return NodeStatus.Success;
        }
        context.Actor.SetFacing(dx >= 0 ? GameFacing.Right : GameFacing.Left);
        float velocity = (float)Math.Max(0, speed(context)) * (dx >= 0 ? 1f : -1f);
        context.Actor.SetVelocity(new UnityEngine.Vector2(velocity, context.Actor.VelocityY));
        return NodeStatus.Running;
    }
    internal override void Abort(BehaviorContext context, AbortReason reason)
    {
        if (context.Actor.IsValid)
            context.Actor.SetVelocity(new UnityEngine.Vector2(0, context.Actor.VelocityY));
    }
}

internal sealed class AttackTargetNode : BehaviorNode
{
    readonly Func<BehaviorContext, double> range;
    readonly Func<BehaviorContext, int> damage;
    readonly Func<BehaviorContext, double> cooldown;
    double readyAt;
    const float KnockbackX = 0.1f;
    const float KnockbackY = -0.05f;
    internal AttackTargetNode(string id, Func<BehaviorContext, double> range, Func<BehaviorContext, int> damage,
        Func<BehaviorContext, double> cooldown) : base(id)
    { this.range = range; this.damage = damage; this.cooldown = cooldown; }
    internal override NodeStatus OnTick(BehaviorContext context)
    {
        M2Attackable? target = context.Actor.Target;
        if (target == null || !target.is_alive || !context.Actor.IsHostileTo(target)) return NodeStatus.Failure;
        if (!BehaviorGeometry.WithinRange(context.Actor, target, Math.Max(0, range(context)))) return NodeStatus.Failure;
        if (context.Time < readyAt) return NodeStatus.Running;
        int amount = Math.Max(0, damage(context));
        if (amount == 0) return NodeStatus.Failure;
        // 经宿主打出带击退和受击反应的攻击；击退朝目标方向。
        float burstVx = target.x >= context.Actor.X ? KnockbackX : -KnockbackX;
        context.Actor.HitTarget(target, amount, burstVx, KnockbackY);
        readyAt = context.Time + Math.Max(0, cooldown(context));
        return target.is_alive ? NodeStatus.Running : NodeStatus.Success;
    }
}
