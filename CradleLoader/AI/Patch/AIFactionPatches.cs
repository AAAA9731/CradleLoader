#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using CradleLoader.API;
using HarmonyLib;
using m2d;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.AI;

/// <summary>
/// 阵营覆盖的挂接点。
/// <list type="bullet">
/// <item><c>can_hit(M2Ray)</c> 后缀：否决敌对关系之外的命中（<see cref="AiFactions.Vetoes"/>）。</item>
/// <item><c>getHitType(M2Ray)</c> 后缀：有阵营覆盖的躯体按阵营换算被打类型（非玩家类躯体一律用 EN 位挨打）；补了 EN 位的射线对没覆盖的目标去掉 EN 位。</item>
/// <item><c>M2Ray.Cast</c> 前缀与收尾：场上有原版敌人本来打不到的己方躯体时，给只有 PR 位的射线临时补上 EN 位（见 <see cref="BeforeCast"/>）。</item>
/// <item><c>NelEnemy.mg_hit</c> 后缀：有阵营覆盖的攻击方按阵营换算射线朝向的一侧。</item>
/// <item><c>EnemyMeshDrawer.BasicColorInit</c> 与 <c>EnemyAnimatorPxl.clearBaseMd</c> 后缀：乘上色调。</item>
/// <item><c>EnemyMeshDrawer.setBorderColor</c> 后缀：换光晕颜色。</item>
/// <item><c>NAI.SearchPlayerDefaultS</c> 后缀：没有覆盖的原版敌人也会去打与它敌对的己方魔物。</item>
/// </list>
/// <c>can_hit</c> 与 <c>getHitType</c> 是虚方法，按声明逐个挂。没有任何覆盖时各补丁直接返回。
/// </summary>
internal static class AIFactionPatches
{
    static readonly FieldInfo MvField = AccessTools.Field(typeof(EnemyAnimatorBase), "Mv");
    static readonly FieldInfo MdNormalField = AccessTools.Field(typeof(EnemyAnimatorPxl), "MdNormal");
    static bool applied;

    internal static void Apply()
    {
        if (applied) return;
        applied = true;

        var harmony = new Harmony("CradleLoader.AI.Faction");
        var canHit = new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterCanHit));
        var hitType = new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterGetHitType));
        var otherHitType = new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterOtherGetHitType));

        Assembly[] assemblies = { typeof(M2Attackable).Assembly, typeof(NelEnemy).Assembly, typeof(AIFactionPatches).Assembly };
        foreach (Assembly assembly in System.Linq.Enumerable.Distinct(assemblies))
        {
            foreach (Type type in CLAPI.Types.Of(assembly))
            {
                if (type.ContainsGenericParameters || type.IsInterface) continue;
                if (typeof(M2Attackable).IsAssignableFrom(type))
                {
                    PatchDeclared(harmony, type, "can_hit", typeof(RAYHIT), canHit);
                    PatchDeclared(harmony, type, "getHitType", typeof(HITTYPE), hitType);
                }
                else if (typeof(IM2RayHitAble).IsAssignableFrom(type))
                {
                    // 可破坏的墙、路障、魔草等：只为补了 EN 位的射线去掉 EN 位，原版判定不变。
                    PatchDeclared(harmony, type, "getHitType", typeof(HITTYPE), otherHitType);
                }
            }
        }

        CLAPI.Errors.Guard(() =>
        {
            harmony.Patch(AccessTools.Method(typeof(M2Ray), nameof(M2Ray.Cast)),
                prefix: new HarmonyMethod(typeof(AIFactionPatches), nameof(BeforeCast)),
                finalizer: new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterCast)));
            harmony.Patch(AccessTools.PropertyGetter(typeof(NelEnemy), "mg_hit"),
                postfix: new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterMgHit)));
            harmony.Patch(AccessTools.Method(typeof(EnemyMeshDrawer), "BasicColorInit", new[] { typeof(MeshDrawer) }),
                postfix: new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterBasicColorInit)));
            harmony.Patch(AccessTools.Method(typeof(EnemyAnimatorPxl), "clearBaseMd", Type.EmptyTypes),
                postfix: new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterClearBaseMd)));
            // 原版敌人的默认搜索只看玩家侧（M2AttackableP）；场上有阵营覆盖的躯体（己方魔物等）时，把与它敌对的也算进候选。
            harmony.Patch(AccessTools.Method(typeof(NAI), nameof(NAI.SearchPlayerDefaultS)),
                postfix: new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterSearchPlayerDefault)));
            // 基类实现：EnemyAnimatorPxl 的重写先调 base 再改透明度，挂在基类上两条路都经过。
            harmony.Patch(AccessTools.Method(typeof(EnemyMeshDrawer), "setBorderColor", new[] { typeof(C32) }),
                postfix: new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterSetBorderColor)));
        }, "applying AI faction patches");
    }

    /// <summary>只挂本类型自己声明的方法。签名不符（如重载）或抽象方法跳过。</summary>
    static void PatchDeclared(Harmony harmony, Type type, string name, Type returnType, HarmonyMethod postfix)
    {
        MethodInfo? method = type.GetMethod(name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
            null, new[] { typeof(M2Ray) }, null);
        if (method == null || method.IsAbstract || method.ReturnType != returnType) return;
        try
        {
            harmony.Patch(method, postfix: postfix);
        }
        catch (Exception ex)
        {
            CLAPI.Errors.Report(ex, $"CradleLoader.AI faction patch on {type.FullName}.{name}");
        }
    }

    static void AfterCanHit(M2Attackable __instance, M2Ray Ray, ref RAYHIT __result)
    {
        if (__result == RAYHIT.NONE) return;
        if (AiFactions.Vetoes(Ray?.Caster, __instance)) __result = RAYHIT.NONE;
    }

    // 正在 Cast 的射线和这次有没有补 EN 位（Cast 只在主线程跑；里面再 Cast 时压栈，收尾时弹出）。
    static readonly Stack<(M2Ray Ray, bool Added)> casts = new Stack<(M2Ray Ray, bool Added)>();

    /// <summary>
    /// 原版射线命中目标分两支：PR 支只认 <see cref="M2AttackableP"/>，EN 支要射线带 EN 位。原版敌人的射线只有 PR 位，
    /// 所以覆盖成玩家侧的原版敌人（己方魔物）它永远打不到。场上有这类躯体时给这种射线临时补 EN 位；
    /// 没覆盖的目标在 <see cref="StripAugmentedEn"/> 里去掉 EN 位，原版敌人互相打不到、可破坏物照旧，打不打己方躯体由 can_hit 的阵营否决决定。
    /// </summary>
    static void BeforeCast(M2Ray __instance)
    {
        bool add = AiFactions.HasEntries
            && (__instance.hittype & HITTYPE.PR_AND_EN) == HITTYPE.PR
            && AiFactions.HasNonPlayerBodiesHostileToEnemies(__instance.Mp);
        if (add) __instance.hittype |= HITTYPE.EN;
        casts.Push((__instance, add));
    }

    static Exception? AfterCast(M2Ray __instance, Exception? __exception)
    {
        if (casts.Count > 0)
        {
            (M2Ray ray, bool added) = casts.Pop();
            if (added) ray.hittype &= ~HITTYPE.EN;
        }

        return __exception;
    }

    static bool IsAugmented(M2Ray? ray) => ray != null && casts.Count > 0 && casts.Peek().Added && ReferenceEquals(casts.Peek().Ray, ray);

    /// <summary>补了 EN 位的射线：没覆盖的目标只该按原版的 PR 支（或带 WALL 的路障支，不看射线的 EN 位）被打，去掉 EN 位。</summary>
    static void StripAugmentedEn(M2Ray? ray, ref HITTYPE result)
    {
        if ((result & HITTYPE.EN) != 0 && (result & HITTYPE.WALL) == 0 && IsAugmented(ray)) result &= ~HITTYPE.EN;
    }

    /// <summary>
    /// 只换 PR、EN 两位，WALL 等其它位保留。原值两位都为 0（如 NONE）时不改，躯体仍不可被打。
    /// 非玩家类躯体（不是 <see cref="M2AttackableP"/>）靠 PR 位挨不了打，只要有一侧会打它就给 EN 位，哪一侧真能打由 can_hit 的阵营否决决定。
    /// </summary>
    static void AfterGetHitType(M2Attackable __instance, M2Ray __0, ref HITTYPE __result)
    {
        if (((int)__result & (int)HITTYPE.PR_AND_EN) == 0) return;
        if (!AiFactions.TryGetFaction(__instance, out string? faction))
        {
            StripAugmentedEn(__0, ref __result);
            return;
        }

        int bits = AiFactions.SideBits(faction!);
        if (bits != 0 && __instance is not M2AttackableP) bits = (int)HITTYPE.EN;
        __result = (HITTYPE)(((int)__result & ~(int)HITTYPE.PR_AND_EN) | bits);
    }

    static void AfterOtherGetHitType(M2Ray __0, ref HITTYPE __result) => StripAugmentedEn(__0, ref __result);

    static void AfterMgHit(NelEnemy __instance, ref MGHIT __result)
    {
        if (!AiFactions.TryGetFaction(__instance, out string? faction)) return;
        __result = (MGHIT)(((int)__result & ~3) | AiFactions.SideBits(faction!));
    }

    static void AfterBasicColorInit(EnemyMeshDrawer __instance, MeshDrawer Md)
    {
        if (!AiFactions.HasEntries || Md == null) return;
        NelEnemy? enemy = OwnerOf(__instance);
        if (enemy == null || !AiFactions.TryGetTint(enemy, out Color tint)) return;
        Md.Col = AiFactions.Tinted(Md.Col, tint);
    }

    /// <summary>
    /// 原版默认搜索之后：没有覆盖的敌人也会盯上与它敌对的、有覆盖的躯体（比如己方魔物），感知规则和原版一样（getSeachPrPow 越小越先）。
    /// 有覆盖的敌人走 <see cref="AiFactions.FindHostileTarget"/>，这里不管；没有任何覆盖时直接返回。
    /// </summary>
    static void AfterSearchPlayerDefault(NelEnemy En, float fix_awake_length, float nearcheck_thresh, float mpf_front,
        float len_add_switching, float len_add_switching_od, ref M2Attackable __result)
    {
        if (!AiFactions.HasEntries || En == null || En.Mp == null || AiFactions.TryGetFaction(En, out _)) return;
        NAI? ai = En.getAI();
        if (ai == null || ai.awake_length == 0f) return;

        string self = AiFactions.Of(En);
        float best = __result == null ? 1000f
            : NAI.getSeachPrPow(En, __result, fix_awake_length, nearcheck_thresh, mpf_front, len_add_switching, len_add_switching_od);
        Map2d mp = En.Mp;
        int count = mp.count_movers;
        for (int i = 0; i < count; i++)
        {
            if (mp.getMv(i) is not M2Attackable target || ReferenceEquals(target, En) || target.destructed || !target.is_alive) continue;
            if (!AiFactions.TryGetFaction(target, out string? faction)) continue;
            if (AiFactions.RelationOf(self, faction!) != AIFactionRelation.Hostile) continue;
            float pow = NAI.getSeachPrPow(En, target, fix_awake_length, nearcheck_thresh, mpf_front, len_add_switching, len_add_switching_od);
            if (pow < best)
            {
                best = pow;
                __result = target;
            }
        }
    }

    static void AfterSetBorderColor(EnemyMeshDrawer __instance, C32 C)
    {
        if (!AiFactions.HasEntries || C == null) return;
        NelEnemy? enemy = OwnerOf(__instance);
        if (enemy == null || !AiFactions.TryGetAura(enemy, out Color aura)) return;
        C.Set(aura.r * 255f, aura.g * 255f, aura.b * 255f, aura.a * 255f);
    }

    static void AfterClearBaseMd(EnemyAnimatorPxl __instance)
    {
        if (!AiFactions.HasEntries) return;
        NelEnemy? enemy = OwnerOf(__instance);
        if (enemy == null || !AiFactions.TryGetTint(enemy, out Color tint)) return;
        var normal = MdNormalField.GetValue(__instance) as MeshDrawer;
        if (normal != null) normal.Col = AiFactions.Tinted(normal.Col, tint);
    }

    /// <summary>原版敌人的绘制器（<see cref="EnemyAnimatorBase"/>）持有 <c>Mv</c>；其它 <see cref="EnemyMeshDrawer"/> 子类不换色。</summary>
    static NelEnemy? OwnerOf(EnemyMeshDrawer drawer)
        => drawer is EnemyAnimatorBase animator ? MvField.GetValue(animator) as NelEnemy : null;
}
