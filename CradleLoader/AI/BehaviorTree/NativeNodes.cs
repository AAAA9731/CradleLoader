#nullable enable
using System;
using m2d;
using nel;

namespace CradleLoader.AI;

/// <summary>原版敌人节点共用的宿主辅助：取宿主敌人，判断票据是否已离开 NAI 队列。</summary>
internal static class NativeEnemyHost
{
    /// <summary>宿主是原版敌人时返回它，否则为 null。NAI 由调用方再判空。</summary>
    internal static NelEnemy? Enemy(AIActor actor) => actor.Character as NelEnemy;

    /// <summary>
    /// 票据已经不在 NAI 队列里（被移除、或对象已被复用成别的票据）。
    /// NAI 复用票据对象（<c>clear().Recreate()</c>），所以还要比较 type 与 priority。
    /// </summary>
    internal static bool IsRemoved(NaTicket ticket, NAI.TYPE type, int priority)
        => ticket.isQuitFinlized() || ticket.type != type || ticket.priority != priority;
}

/// <summary>
/// 让原版敌人执行一个票据动作（NAI.TYPE）。动画、判定、伤害都是原版的，节点只决定何时开始、何时算完成。
/// 票据按原版 <c>AddTicket</c> 加入（BACKSTEP 用 <c>AddTicketBackStep(priority, 6, 15)</c>，原版也是这组参数）。
/// 完成判断：票据 quit 后，若 <c>waitRecovery</c> 则等它从队列移除（原版 after_delay 倒数完）再成功。
/// 票据 quit 时 <c>t</c> 仍为 0 且本次是第一次检查，视为这只敌人不支持该动作，返回 Failure（WAIT 除外）。
/// 宿主不是 <see cref="NelEnemy"/> 时返回 Failure。
/// </summary>
internal sealed class NativeActionNode : BehaviorNode
{
    const float BackStepMinLength = 6f;
    const float BackStepMaxLength = 15f;

    readonly NAI.TYPE type;
    readonly Func<BehaviorContext, int> priority;
    readonly bool waitRecovery;
    NaTicket? ticket;
    int ticketPriority;
    int ticketAge;

    internal NativeActionNode(string id, NAI.TYPE type, Func<BehaviorContext, int> priority, bool waitRecovery) : base(id)
    {
        this.type = type;
        this.priority = priority;
        this.waitRecovery = waitRecovery;
    }

    internal override NodeStatus OnTick(BehaviorContext context)
    {
        NAI? nai = NativeEnemyHost.Enemy(context.Actor)?.getAI();
        if (nai == null) return NodeStatus.Failure;

        if (ticket == null)
        {
            if (!Start(nai, context)) return NodeStatus.Failure;
            return NodeStatus.Running;
        }

        ticketAge++;
        NaTicket current = ticket;
        if (current.isError()) return Finish(NodeStatus.Failure);

        bool removed = NativeEnemyHost.IsRemoved(current, type, ticketPriority);
        if (!removed && !current.isQuit()) return NodeStatus.Running;
        if (ticketAge == 1 && current.t <= 0f && current.isQuit() && type != NAI.TYPE.WAIT) return Finish(NodeStatus.Failure);
        if (waitRecovery && !removed) return NodeStatus.Running;
        return Finish(NodeStatus.Success);
    }

    bool Start(NAI nai, BehaviorContext context)
    {
        int value = priority(context);
        NaTicket? added = type == NAI.TYPE.BACKSTEP
            ? nai.AddTicketBackStep(value, BackStepMinLength, BackStepMaxLength)
            : nai.AddTicket(type, value);
        if (added == null) return false;
        ticket = added;
        ticketPriority = value;
        ticketAge = 0;
        return true;
    }

    NodeStatus Finish(NodeStatus status)
    {
        ticket = null;
        return status;
    }

    internal override void Abort(BehaviorContext context, AbortReason reason) => Release();

    /// <summary>票据还在等待时让它 quit，NAI 随后按原版流程移除。</summary>
    void Release()
    {
        if (ticket != null && !NativeEnemyHost.IsRemoved(ticket, type, ticketPriority) && !ticket.isQuit()) ticket.quit();
        ticket = null;
    }
}

/// <summary>
/// 原版敌人向目标移动（"Vanilla" 分类）：用原版 <c>AddMoveTicketFor</c> 加移动票据，目标落脚点取 <c>mbottom</c>。
/// 进入 <c>stopDistance</c> 或票据结束即成功；没有目标或原版拒绝加入票据时失败。
/// </summary>
internal sealed class NativeMoveToNode : BehaviorNode
{
    readonly Func<BehaviorContext, double> stopDistance;
    NaTicket? ticket;
    NAI.TYPE ticketType;
    int ticketPriority;

    internal NativeMoveToNode(string id, Func<BehaviorContext, double> stopDistance) : base(id)
    {
        this.stopDistance = stopDistance;
    }

    internal override NodeStatus OnTick(BehaviorContext context)
    {
        NAI? nai = NativeEnemyHost.Enemy(context.Actor)?.getAI();
        M2Attackable? target = context.Actor.Target;
        if (nai == null || target == null)
        {
            Release();
            return NodeStatus.Failure;
        }

        if (BehaviorGeometry.WithinRange(context.Actor, target, Math.Max(0, stopDistance(context))))
        {
            Release();
            return NodeStatus.Success;
        }

        if (ticket == null)
        {
            NaTicket? added = nai.AddMoveTicketFor(target.x, target.mbottom);
            if (added == null) return NodeStatus.Failure;
            ticket = added;
            ticketType = added.type;
            ticketPriority = added.priority;
            return NodeStatus.Running;
        }

        if (ticket.isError())
        {
            Release();
            return NodeStatus.Failure;
        }
        if (ticket.isQuit() || NativeEnemyHost.IsRemoved(ticket, ticketType, ticketPriority))
        {
            Release();
            return NodeStatus.Success;
        }
        return NodeStatus.Running;
    }

    internal override void Abort(BehaviorContext context, AbortReason reason) => Release();

    /// <summary>票据还在等待时让它 quit，NAI 随后按原版流程移除。</summary>
    void Release()
    {
        if (ticket != null && !NativeEnemyHost.IsRemoved(ticket, ticketType, ticketPriority) && !ticket.isQuit()) ticket.quit();
        ticket = null;
    }
}

/// <summary>
/// 原版敌人寻找目标（"Vanilla" 分类）：调 <c>NAI.FD_SearchPlayer(enemy, 0)</c>，找到且与它敌对就设为行为的目标（同时写 <c>NAI.AimPr</c>）。
/// 有阵营覆盖的敌人，委托已换成找敌对目标的版本（见 <see cref="AiFactions"/>）。
/// </summary>
internal sealed class NativeFindTargetNode : BehaviorNode
{
    internal NativeFindTargetNode(string id) : base(id) { }

    internal override NodeStatus OnTick(BehaviorContext context)
    {
        NelEnemy? enemy = NativeEnemyHost.Enemy(context.Actor);
        NAI? nai = enemy?.getAI();
        if (enemy == null || nai == null) return NodeStatus.Failure;

        // 原版只在 NAI.consider 里懒加载这个委托，被接管的敌人 consider 已被压制，所以这里照原版补上默认搜索。
        nai.FD_SearchPlayer ??= nai.SearchPlayerDefault;
        M2Attackable? found = nai.FD_SearchPlayer(enemy, 0f);
        if (found == null || !context.Actor.IsHostileTo(found)) return NodeStatus.Failure;
        return context.Actor.SetTarget(found) ? NodeStatus.Success : NodeStatus.Failure;
    }
}
