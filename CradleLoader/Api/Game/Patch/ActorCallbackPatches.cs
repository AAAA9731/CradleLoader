using System.Reflection;
using HarmonyLib;
using m2d;
using nel;
using CradleLoader.API;

namespace CradleLoader.API.Patch
{
    /// <summary>Low-level HP damage entry shared by PR and NelEnemy, so one patch covers both; <c>__result</c> is the HP actually lost.</summary>
    [HarmonyPatch(typeof(M2Attackable), nameof(M2Attackable.applyHpDamage), new[] { typeof(int), typeof(bool), typeof(AttackInfo) })]
    internal static class Patch_M2Attackable_applyHpDamage_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(M2Attackable __instance, int __result)
        {
            if (__result == 0)
            {
                return;
            }

            GameCallbackChannels.HpDamageApplied.Publish(() => new HpDamageAppliedEventArgs(__instance, __result, __instance.hp));
        }
    }

    /// <summary>
    /// Low-level MP damage entry; <c>__result</c> is the MP actually removed. Overrides in PR, NelEnemy and their subclasses all end up calling back here,
    /// so only the base class is patched; patching the overrides as well would publish the same damage twice.
    /// </summary>
    [HarmonyPatch(typeof(M2Attackable), nameof(M2Attackable.applyMpDamage), new[] { typeof(int), typeof(bool), typeof(AttackInfo) })]
    internal static class Patch_M2Attackable_applyMpDamage_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(M2Attackable __instance, int __result)
        {
            if (__result == 0)
            {
                return;
            }

            GameCallbackChannels.MpDamageApplied.Publish(() => new MpDamageAppliedEventArgs(__instance, __result, __instance.mp));
        }
    }


    /// <summary>The only place that actually changes the <c>hp</c> field; one patch covers both PR and NelEnemy.</summary>
    [HarmonyPatch(typeof(M2Attackable), nameof(M2Attackable.cureHp), new[] { typeof(int) })]
    internal static class Patch_M2Attackable_cureHp_Callbacks
    {
        [HarmonyPrefix]
        static void Prefix(M2Attackable __instance, out int __state) => __state = __instance.hp;

        [HarmonyPostfix]
        static void Postfix(M2Attackable __instance, int __state)
        {
            int delta = __instance.hp - __state;
            if (delta > 0)
            {
                GameCallbackChannels.RecoveryApplied.Publish(() => new RecoveryAppliedEventArgs(__instance, delta, 0));
            }
        }
    }

    /// <summary>Mirror of <see cref="Patch_M2Attackable_cureHp_Callbacks"/> for MP.</summary>
    [HarmonyPatch(typeof(M2Attackable), nameof(M2Attackable.cureMp), new[] { typeof(int) })]
    internal static class Patch_M2Attackable_cureMp_Callbacks
    {
        [HarmonyPrefix]
        static void Prefix(M2Attackable __instance, out int __state) => __state = __instance.mp;

        [HarmonyPostfix]
        static void Postfix(M2Attackable __instance, int __state)
        {
            int delta = __instance.mp - __state;
            if (delta > 0)
            {
                GameCallbackChannels.RecoveryApplied.Publish(() => new RecoveryAppliedEventArgs(__instance, 0, delta));
            }
        }
    }

    /// <summary>
    /// <c>M2Ser.Add</c> handles both adding and refreshing a status ailment. The prefix checks by bit whether the status is already present, and the postfix picks the event from that.
    /// Not <c>Find</c>: an entry fading out is still in the list but already gone as far as vanilla <c>has</c> is concerned, so applying it again should count as adding.
    /// </summary>
    [HarmonyPatch(typeof(M2Ser), nameof(M2Ser.Add))]
    internal static class Patch_M2Ser_Add_Callbacks
    {
        [HarmonyPrefix]
        static void Prefix(M2Ser __instance, SER ser, out bool __state) => __state = __instance.has(ser);

        [HarmonyPostfix]
        static void Postfix(M2Ser __instance, SER ser, bool __state, M2SerItem __result)
        {
            // During a load rebuild statuses are read back one by one from the save, not applied by anyone; when Add did not add (list not built) there is no status to publish either.
            if (GameStateWatch.Rebuilding || __result == null || __instance.Mv is not M2Attackable target)
            {
                return;
            }

            if (__state)
            {
                GameCallbackChannels.StatusRefreshed.Publish(() => new StatusChangedEventArgs(target, ser));
            }
            else
            {
                GameCallbackChannels.StatusAdded.Publish(() => new StatusChangedEventArgs(target, ser));
            }
        }
    }

    /// <summary><c>M2Ser.removeBit</c> clears bits unconditionally; only a real flip from present to absent counts as a status removal.</summary>
    [HarmonyPatch(typeof(M2Ser), nameof(M2Ser.removeBit))]
    internal static class Patch_M2Ser_removeBit_Callbacks
    {
        [HarmonyPrefix]
        static void Prefix(M2Ser __instance, SER ser, out bool __state)
            => __state = (__instance.ser_bits & (ulong)(1L << (int)ser)) != 0;

        [HarmonyPostfix]
        static void Postfix(M2Ser __instance, SER ser, bool __state)
        {
            // During a load rebuild, expired save entries get Cured once; that is not a status actually being removed from the player, so nothing is published.
            if (!__state || GameStateWatch.Rebuilding || __instance.Mv is not M2Attackable target)
            {
                return;
            }

            GameCallbackChannels.StatusRemoved.Publish(() => new StatusChangedEventArgs(target, ser));
        }
    }

    /// <summary>Knockback entry on the enemy side.</summary>
    [HarmonyPatch(typeof(NelEnemy), nameof(NelEnemy.addKnockbackVelocity),
        new[] { typeof(float), typeof(AttackInfo), typeof(M2Attackable), typeof(FOCTYPE) })]
    internal static class Patch_NelEnemy_addKnockbackVelocity_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(NelEnemy __instance, float v0)
            => GameCallbackChannels.KnockbackApplied.Publish(() => new KnockbackAppliedEventArgs(__instance, v0));
    }

    /// <summary>Knockback entry on the player side.</summary>
    [HarmonyPatch(typeof(PR), nameof(PR.addKnockbackVelocity),
        new[] { typeof(float), typeof(AttackInfo), typeof(M2Attackable), typeof(FOCTYPE) })]
    internal static class Patch_PR_addKnockbackVelocity_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(PR __instance, float v0)
            => GameCallbackChannels.KnockbackApplied.Publish(() => new KnockbackAppliedEventArgs(__instance, v0));
    }

    /// <summary>Top-level entry of player attacks; actual damage is computed from hp/mp before and after rather than trusting <c>__result</c>. The target method has <c>ref</c> parameters, so it is resolved at run time with <c>TargetMethod</c>.</summary>
    [HarmonyPatch]
    internal static class Patch_PR_applyDamage_Callbacks
    {
        static MethodBase TargetMethod()
            => AccessTools.Method(typeof(PR), nameof(PR.applyDamage),
                new[] { typeof(NelAttackInfo), typeof(HITTYPE).MakeByRefType(), typeof(bool) });

        [HarmonyPrefix]
        static void Prefix(PR __instance, out (int hp, int mp) __state) => __state = (__instance.hp, __instance.mp);

        [HarmonyPostfix]
        static void Postfix(PR __instance, (int hp, int mp) __state)
        {
            int hp = __state.hp - __instance.hp;
            int mp = __state.mp - __instance.mp;
            if (hp != 0 || mp != 0)
            {
                GameCallbackChannels.DamageApplied.Publish(() => new DamageAppliedEventArgs(__instance, hp, mp));
            }
        }
    }

    /// <summary>Top-level damage entry on the enemy side, mirroring <see cref="Patch_PR_applyDamage_Callbacks"/>.</summary>
    [HarmonyPatch]
    internal static class Patch_NelEnemy_applyDamage_Callbacks
    {
        static MethodBase TargetMethod()
            => AccessTools.Method(typeof(NelEnemy), nameof(NelEnemy.applyDamage),
                new[] { typeof(NelAttackInfo), typeof(HITTYPE).MakeByRefType(), typeof(bool) });

        [HarmonyPrefix]
        static void Prefix(NelEnemy __instance, out (int hp, int mp) __state) => __state = (__instance.hp, __instance.mp);

        [HarmonyPostfix]
        static void Postfix(NelEnemy __instance, (int hp, int mp) __state)
        {
            int hp = __state.hp - __instance.hp;
            int mp = __state.mp - __instance.mp;
            if (hp != 0 || mp != 0)
            {
                GameCallbackChannels.DamageApplied.Publish(() => new DamageAppliedEventArgs(__instance, hp, mp));
            }
        }
    }
}
