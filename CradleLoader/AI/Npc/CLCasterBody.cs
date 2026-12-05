#nullable enable
using m2d;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.AI;

/// <summary>
/// 自定义 NPC 躯体的共同基类：实现原版 <see cref="M2MagicCaster"/>，让行为树和 <see cref="AIActor.CastMagic"/> 能用它放魔法。
/// 各成员照原版 NelEnemy 的最简版本，瞄准取挂在它身上的 AI 目标（没有目标就朝面向的方向）。
/// </summary>
internal abstract class CLCasterBody : M2AttackableP, M2MagicCaster
{
    public bool disappearing => destructed || !is_alive;

    public Vector2 getCenter() => new Vector2(x, y);

    public int getAimPosition(MagicItem Mg, out Vector2 Pos, out IM2RayHitAble AimTarget)
    {
        M2Attackable? target = AIActorRegistry.Find(this)?.Target;
        if (target != null)
        {
            AimTarget = target;
            Pos = target.getTargetPos();
            return -1;
        }
        AimTarget = null!;
        Pos = new Vector2(x + 4 * CAim._XD(aim), y);
        return (int)aim;
    }

    public void initChantMagicAwaken(MagicItem Mg) { }

    public float getPoseAngleRForCaster() => 0f;

    public float getHpDamagePublishRatio(MagicItem Mg) => 1f;

    public float getCastingTimeScale(MagicItem Mg) => baseTS;

    public float getCastableMp() => mp;

    // 与原版 NelEnemy.canHoldMagic 一致：只在准备魔法阵时持有魔法。
    public bool canHoldMagic(MagicItem Mg) => Mg.isPreparingCircle;

    public bool isManipulatingMagic(MagicItem Mg) => false;

    public bool initPublishAtk(MagicItem Mg, NelAttackInfo Atk, HITTYPE hittype, M2Ray.M2RayHittedItem HitMv)
        => HitMv != null || Mg == null || !Mg.is_normal_attack || is_alive;

    public void initPublishKill(M2MagicCaster Target) { }

    public AIM getAimForCaster() => aim;

    public void setAimForCaster(AIM a) => setAim(a, true);

    public bool isShieldOpening() => false;
}
