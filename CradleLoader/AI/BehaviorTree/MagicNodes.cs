#nullable enable
using System;
using CradleLoader.Magic;
using m2d;
using nel;

namespace CradleLoader.AI;

/// <summary>
/// 让 AI 宿主放 CradleLoader 自定义魔法（.cmagic）。施法者必须实现原版 <see cref="M2MagicCaster"/>：
/// 原版敌人是；自定义 NPC 躯体（<c>CLCasterBody</c> 的派生类，含 .cnpc 与内置 custom.basic）也是；原版 NPC（M2EventItem）不是，放不了。
/// </summary>
internal static class AiMagic
{
    /// <summary>
    /// 立即放出 <paramref name="magicId"/>（带 MGHIT.IMMEDIATE，不咏唱）。阵营位：有阵营（覆盖，或 .cnpc 等给的默认阵营）的躯体
    /// 按 <see cref="AiFactions.Of"/> 换算（<see cref="AiFactions.SideBits"/>），与 HitTarget 判定一致；中立阵营为 0，不命中任何躯体。
    /// 两者都没有的原版敌人用它自己的 mg_hit，玩家侧躯体（M2AttackableP）打敌人，其它打玩家侧。放不了返回 null。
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

    /// <summary>有阵营覆盖，或躯体是 AINpc 且生成时给了默认阵营。</summary>
    static bool HasExplicitFaction(M2Attackable caster)
        => AiFactions.TryGetFaction(caster, out _) || (AIActorRegistry.Find(caster) is AINpc npc && npc.DefaultFaction != null);
}

/// <summary>
/// 放一个自定义魔法。<c>waitFinish</c> 为真时等魔法结束（被回收，或对象被复用成别的魔法）才成功。
/// 魔法对象来自原版对象池会被复用，所以记下放出时的 id 来认。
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

    // 中断时不收回已放出的魔法，让它飞完。
    internal override void Abort(BehaviorContext context, AbortReason reason) => item = null;
}
