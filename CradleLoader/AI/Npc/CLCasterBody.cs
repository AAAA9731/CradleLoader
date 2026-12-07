#nullable enable
using m2d;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.AI;

/// <summary>
/// Common base class of custom NPC bodies: implements the game's <see cref="M2MagicCaster"/> so behavior trees and <see cref="AIActor.CastMagic"/> can cast magic with it.
/// Each member follows the simplest form of the game's NelEnemy; aiming uses the AI target attached to it (or its facing direction without a target).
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

    // Same as the game's NelEnemy.canHoldMagic: holds magic only while preparing the magic circle.
    public bool canHoldMagic(MagicItem Mg) => Mg.isPreparingCircle;

    public bool isManipulatingMagic(MagicItem Mg) => false;

    public bool initPublishAtk(MagicItem Mg, NelAttackInfo Atk, HITTYPE hittype, M2Ray.M2RayHittedItem HitMv)
        => HitMv != null || Mg == null || !Mg.is_normal_attack || is_alive;

    public void initPublishKill(M2MagicCaster Target) { }

    public AIM getAimForCaster() => aim;

    public void setAimForCaster(AIM a) => setAim(a, true);

    public bool isShieldOpening() => false;
}
