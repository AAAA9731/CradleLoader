#nullable enable
using System;
using CradleLoader.Magic;
using m2d;
using nel;

namespace CradleLoader.AI;

/// <summary>
/// Makes the AI host cast a CradleLoader custom magic (.cmagic). The caster must implement the game's <see cref="M2MagicCaster"/>:
/// vanilla enemies do; custom NPC bodies (subclasses of <c>CLCasterBody</c>, including .cnpc and the built-in custom.basic) do too; vanilla NPCs (M2EventItem) do not and cannot cast.
/// </summary>
internal static class AiMagic
{
    /// <summary>
    /// Casts <paramref name="magicId"/> immediately (with MGHIT.IMMEDIATE, no chanting). Side bits: a body with a faction (override, or a default faction from .cnpc etc.)
    /// converts it via <see cref="AiFactions.Of"/> (<see cref="AiFactions.SideBits"/>), consistent with the HitTarget check; the neutral faction gives 0 and hits no body.
    /// A vanilla enemy with neither uses its own mg_hit; player-side bodies (M2AttackableP) hit enemies, others hit the player side. Returns null if it cannot cast.
    /// </summary>
    internal static MagicItem? Cast(M2Attackable? caster, string magicId)
    {
        if (caster is not M2MagicCaster magicCaster || caster.destructed || !caster.is_alive) return null;
        if (string.IsNullOrEmpty(magicId)) return null;
        int kind = MagicAPI.GetNumericId(magicId);
        if (kind == 0) return null;
        if (M2DBase.Instance is not NelM2DBase m2d || m2d.MGC == null) return null;
        MGHIT side;
        if (HasExplicitFaction(caster))
        {
            side = (MGHIT)AiFactions.SideBits(AiFactions.Of(caster));
        }
        else
        {
            side = caster switch
            {
                NelEnemy enemy => enemy.mg_hit,
                M2AttackableP => MGHIT.PR,
                _ => MGHIT.EN,
            };
        }
        return m2d.MGC.setMagic(magicCaster, (MGKIND)kind, side | MGHIT.IMMEDIATE);
    }

    /// <summary>Has a faction override, or the body is an AINpc given a default faction at spawn.</summary>
    static bool HasExplicitFaction(M2Attackable caster)
        => AiFactions.TryGetFaction(caster, out _) || (AIActorRegistry.Find(caster) is AINpc npc && npc.DefaultFaction != null);
}

/// <summary>
/// Casts a custom magic. With <c>waitFinish</c> true it succeeds only once the magic ends (recycled, or the object reused for another magic).
/// Magic objects come from the game's object pool and get reused, so the id at cast time is kept to recognize it.
/// </summary>
internal sealed class CastMagicNode : BehaviorNode
{
    readonly string magicId;
    readonly bool waitFinish;
    MagicItem? item;
    int itemId;

    internal CastMagicNode(string id, string magicId, bool waitFinish) : base(id)
    {
        this.magicId = magicId;
        this.waitFinish = waitFinish;
    }

    internal override NodeStatus OnTick(BehaviorContext context)
    {
        if (item == null)
        {
            MagicItem? cast = context.Actor.CastMagicItem(magicId);
            if (cast == null) return NodeStatus.Failure;
            if (!waitFinish) return NodeStatus.Success;
            item = cast;
            itemId = cast.id;
            return NodeStatus.Running;
        }
        if (item.id == itemId && !item.killed) return NodeStatus.Running;
        item = null;
        return NodeStatus.Success;
    }

    // On interruption, magic already cast is not recalled and flies on.
    internal override void Abort(BehaviorContext context, AbortReason reason) => item = null;
}
