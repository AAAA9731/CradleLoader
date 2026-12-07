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
/// Hook points for faction overrides.
/// <list type="bullet">
/// <item><c>can_hit(M2Ray)</c> postfix: vetoes hits outside hostile relations (<see cref="AiFactions.Vetoes"/>).</item>
/// <item><c>getHitType(M2Ray)</c> postfix: bodies with a faction override convert their hit type by faction (non-player bodies always take hits on the EN bit); rays with an added EN bit drop it for targets without an override.</item>
/// <item><c>M2Ray.Cast</c> prefix and finalizer: when the field has allied bodies vanilla enemies could not hit otherwise, rays with only the PR bit temporarily get the EN bit (see <see cref="BeforeCast"/>).</item>
/// <item><c>NelEnemy.mg_hit</c> postfix: attackers with a faction override convert the side their rays face by faction.</item>
/// <item><c>EnemyMeshDrawer.BasicColorInit</c> and <c>EnemyAnimatorPxl.clearBaseMd</c> postfixes: multiply in the tint.</item>
/// <item><c>EnemyMeshDrawer.setBorderColor</c> postfix: changes the aura color.</item>
/// <item><c>NAI.SearchPlayerDefaultS</c> postfix: vanilla enemies without an override also attack allied monsters hostile to them.</item>
/// </list>
/// <c>can_hit</c> and <c>getHitType</c> are virtual, so each declaration is patched separately. With no overrides at all, every patch returns immediately.
/// </summary>
internal static class AIFactionPatches
{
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
                    PatchDeclared(harmony, type, nameof(M2Attackable.can_hit), typeof(RAYHIT), canHit);
                    PatchDeclared(harmony, type, nameof(M2Attackable.getHitType), typeof(HITTYPE), hitType);
                }
                else if (typeof(IM2RayHitAble).IsAssignableFrom(type))
                {
                    // Breakable walls, barricades, magic grass, etc.: only drop the EN bit for rays that had it added; vanilla checks are unchanged.
                    PatchDeclared(harmony, type, nameof(IM2RayHitAble.getHitType), typeof(HITTYPE), otherHitType);
                }
            }
        }

        CLAPI.Errors.Guard(() =>
        {
            harmony.Patch(AccessTools.Method(typeof(M2Ray), nameof(M2Ray.Cast)),
                prefix: new HarmonyMethod(typeof(AIFactionPatches), nameof(BeforeCast)),
                finalizer: new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterCast)));
            harmony.Patch(AccessTools.PropertyGetter(typeof(NelEnemy), nameof(NelEnemy.mg_hit)),
                postfix: new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterMgHit)));
            harmony.Patch(AccessTools.Method(typeof(EnemyMeshDrawer), nameof(EnemyMeshDrawer.BasicColorInit), new[] { typeof(MeshDrawer) }),
                postfix: new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterBasicColorInit)));
            harmony.Patch(AccessTools.Method(typeof(EnemyAnimatorPxl), nameof(EnemyAnimatorPxl.clearBaseMd), Type.EmptyTypes),
                postfix: new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterClearBaseMd)));
            // The vanilla enemy's default search only looks at the player side (M2AttackableP); when the field has bodies with a faction override (allied monsters etc.), the ones hostile to it are candidates too.
            harmony.Patch(AccessTools.Method(typeof(NAI), nameof(NAI.SearchPlayerDefaultS)),
                postfix: new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterSearchPlayerDefault)));
            // Base implementation: EnemyAnimatorPxl's override calls base first and then changes alpha, so patching the base covers both paths.
            harmony.Patch(AccessTools.Method(typeof(EnemyMeshDrawer), nameof(EnemyMeshDrawer.setBorderColor), new[] { typeof(C32) }),
                postfix: new HarmonyMethod(typeof(AIFactionPatches), nameof(AfterSetBorderColor)));
        }, "applying AI faction patches");
    }

    /// <summary>Patches only methods declared by this type itself. Skips mismatched signatures (such as overloads) and abstract methods.</summary>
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

    // The ray being Cast and whether this Cast added the EN bit (Cast runs only on the main thread; nested Casts push onto the stack and the finalizer pops).
    static readonly Stack<(M2Ray Ray, bool Added)> casts = new Stack<(M2Ray Ray, bool Added)>();

    /// <summary>
    /// Vanilla rays hit targets on two branches: the PR branch only accepts <see cref="M2AttackableP"/>, the EN branch needs the EN bit on the ray. Vanilla enemy rays have only the PR bit,
    /// so a vanilla enemy overridden to the player side (an allied monster) can never be hit by them. When such bodies are on the field these rays temporarily get the EN bit;
    /// targets without an override drop it in <see cref="StripAugmentedEn"/>, so vanilla enemies still cannot hit each other, breakables behave as before, and whether allied bodies get hit is decided by the can_hit faction veto.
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

    /// <summary>Rays with an added EN bit: targets without an override should only be hit through the vanilla PR branch (or the barricade branch with WALL, which ignores the ray's EN bit), so the EN bit is dropped.</summary>
    static void StripAugmentedEn(M2Ray? ray, ref HITTYPE result)
    {
        if ((result & HITTYPE.EN) != 0 && (result & HITTYPE.WALL) == 0 && IsAugmented(ray)) result &= ~HITTYPE.EN;
    }

    /// <summary>
    /// Only the PR and EN bits change; WALL and other bits are kept. If both bits were 0 (such as NONE) nothing changes and the body still cannot be hit.
    /// Non-player bodies (not <see cref="M2AttackableP"/>) cannot be hit through the PR bit, so they get the EN bit whenever any side would attack them; which side can actually hit is decided by the can_hit faction veto.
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
    /// After the vanilla default search: enemies without an override also lock onto bodies with an override that are hostile to them (such as allied monsters), with the same perception rules as vanilla (lower getSeachPrPow first).
    /// Enemies with an override use <see cref="AiFactions.FindHostileTarget"/> and are not handled here; returns immediately when there are no overrides at all.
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
        MeshDrawer? normal = __instance.MdNormal;
        if (normal != null) normal.Col = AiFactions.Tinted(normal.Col, tint);
    }

    /// <summary>The vanilla enemy drawer (<see cref="EnemyAnimatorBase"/>) holds <c>Mv</c>; other <see cref="EnemyMeshDrawer"/> subclasses are not recolored.</summary>
    static NelEnemy? OwnerOf(EnemyMeshDrawer drawer)
        => drawer is EnemyAnimatorBase animator ? animator.Mv : null;
}
