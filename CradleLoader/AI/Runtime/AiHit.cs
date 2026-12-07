#nullable enable
using m2d;
using nel;

namespace CradleLoader.AI;

/// <summary>Behavior tree attack: builds an NelAttackInfo and goes through the target's vanilla hit flow.</summary>
internal static class AiHit
{
    /// <summary>Horizontal knockback distance (map units): 0.3 of knockback_len in EnemyAttr.</summary>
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
