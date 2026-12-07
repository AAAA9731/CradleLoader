#nullable enable
using System;
using m2d;
using nel;

namespace CradleLoader.AI;

/// <summary>Host helpers shared by vanilla enemy nodes: gets the host enemy and tells whether a ticket has left the NAI queue.</summary>
internal static class NativeEnemyHost
{
    /// <summary>Returns the host if it is a vanilla enemy, otherwise null. Callers null-check NAI themselves.</summary>
    internal static NelEnemy? Enemy(AIActor actor) => actor.Character as NelEnemy;

    /// <summary>
    /// The ticket is no longer in the NAI queue (removed, or the object reused for another ticket).
    /// NAI reuses ticket objects (<c>clear().Recreate()</c>), so type and priority are compared too.
    /// </summary>
    internal static bool IsRemoved(NaTicket ticket, NAI.TYPE type, int priority)
        => ticket.isQuitFinlized() || ticket.type != type || ticket.priority != priority;
}

/// <summary>
/// Makes a vanilla enemy perform a ticket action (NAI.TYPE). Animation, hit checks and damage are vanilla; the node only decides when it starts and when it counts as done.
/// The ticket is added with the game's <c>AddTicket</c> (BACKSTEP uses <c>AddTicketBackStep(priority, 6, 15)</c>, the same arguments the game uses).
/// Completion: after the ticket quits, with <c>waitRecovery</c> it waits until the ticket is removed from the queue (the game's after_delay countdown ends) before succeeding.
/// If the ticket quits with <c>t</c> still 0 on the first check, this enemy is taken as not supporting the action and the node returns Failure (except WAIT).
/// Returns Failure if the host is not a <see cref="NelEnemy"/>.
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

    /// <summary>Makes a still-waiting ticket quit; NAI then removes it the vanilla way.</summary>
    void Release()
    {
        if (ticket != null && !NativeEnemyHost.IsRemoved(ticket, type, ticketPriority) && !ticket.isQuit()) ticket.quit();
        ticket = null;
    }
}

/// <summary>
/// A vanilla enemy moves toward the target ("Vanilla" category): adds a move ticket with the game's <c>AddMoveTicketFor</c>, using <c>mbottom</c> as the target's footing.
/// Succeeds within <c>stopDistance</c> or when the ticket ends; fails with no target or if the game refuses the ticket.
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

    /// <summary>Makes a still-waiting ticket quit; NAI then removes it the vanilla way.</summary>
    void Release()
    {
        if (ticket != null && !NativeEnemyHost.IsRemoved(ticket, ticketType, ticketPriority) && !ticket.isQuit()) ticket.quit();
        ticket = null;
    }
}

/// <summary>
/// A vanilla enemy looks for a target ("Vanilla" category): calls <c>NAI.FD_SearchPlayer(enemy, 0)</c> and, if it finds a hostile one, sets it as the behavior's target (also writing <c>NAI.AimPr</c>).
/// For enemies with a faction override the delegate has been replaced with one that looks for hostile targets (see <see cref="AiFactions"/>).
/// </summary>
internal sealed class NativeFindTargetNode : BehaviorNode
{
    internal NativeFindTargetNode(string id) : base(id) { }

    internal override NodeStatus OnTick(BehaviorContext context)
    {
        NelEnemy? enemy = NativeEnemyHost.Enemy(context.Actor);
        NAI? nai = enemy?.getAI();
        if (enemy == null || nai == null) return NodeStatus.Failure;

        // The game lazily loads this delegate only in NAI.consider, which is suppressed for taken-over enemies, so the default search is filled in here the vanilla way.
        nai.FD_SearchPlayer ??= nai.SearchPlayerDefault;
        M2Attackable? found = nai.FD_SearchPlayer(enemy, 0f);
        if (found == null || !context.Actor.IsHostileTo(found)) return NodeStatus.Failure;
        return context.Actor.SetTarget(found) ? NodeStatus.Success : NodeStatus.Failure;
    }
}
