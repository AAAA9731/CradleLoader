#nullable enable
using m2d;
using nel;

namespace CradleLoader.AI;

/// <summary>行为树的攻击：构造 NelAttackInfo，走目标的原版受击流程。</summary>
internal static class AiHit
{
    /// <summary>水平击退距离（地图单位），取 EnemyAttr 中 knockback_len 的 0.3。</summary>
    const float KnockbackLen = 0.3f;

    internal static int Apply(M2Attackable? attacker, M2Attackable target, int damage, float burstVx, float burstVy)
    {
        var atk = new NelAttackInfo
        {
            AttackFrom = attacker,
            hpdmg0 = damage,
            attr = XX.MGATTR.NORMAL,
            ndmg = NDMG.NORMAL,
            burst_vx = burstVx,
            burst_vy = burstVy,
            knockback_len = KnockbackLen,
            knockback_ratio_p = 1f,
        };
        atk.HitXy(target.x, target.y);
        if (target is NelM2Attacker nel)
        {
            HITTYPE hit = HITTYPE.NONE;
            return nel.applyDamage(atk, ref hit, false);
        }
        return target.applyHpDamage(damage, false, atk);
    }
}
