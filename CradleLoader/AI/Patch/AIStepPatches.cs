#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CradleLoader.API;
using HarmonyLib;
using m2d;
using nel;

namespace CradleLoader.AI;

/// <summary>
/// 行为树的步进入口：挂在每个宿主类型声明的 <c>runPre</c> 后缀上，步进量取宿主自己的 TS（<c>M2Mover.TS</c>）。
/// 只在运行时类型链上最派生的、挂了补丁的 <c>runPre</c> 返回时步进：子类 runPre 调 <c>base.runPre()</c> 时，
/// 基类后缀先于子类的状态机返回，跳过它，行为树在宿主本帧的状态机之后才步进。
/// 原版 <c>Map2d.mvRunPre</c> 逐个调用 runPre；宿主 TS 为 0（暂停）时 <see cref="AIActor"/> 不步进，所以暂停、慢动作与原版一致。
/// </summary>
internal static class AIStepPatches
{
    static long pass;
    static bool applied;

    /// <summary>挂了 runPre 后缀成功的类型。</summary>
    static readonly HashSet<Type> patchedRunPre = new HashSet<Type>();

    /// <summary>运行时类型 → 步进用的 runPre 所属类型（沿基类链找到的第一个挂了补丁的），没有则为 null。</summary>
    static readonly Dictionary<Type, Type?> owners = new Dictionary<Type, Type?>();

    internal static void Apply()
    {
        if (applied) return;
        applied = true;

        var harmony = new Harmony("CradleLoader.AI.Step");
        harmony.Patch(AccessTools.Method(typeof(Map2d), nameof(Map2d.mvRunPre)), prefix: new HarmonyMethod(typeof(AIStepPatches), nameof(BeginPass)));

        var postfix = new HarmonyMethod(typeof(AIStepPatches), nameof(AfterRunPre));
        // 子类可能重写 runPre 且不调 base，所以每个声明了 runPre 的宿主类型都单独挂。
        // 加载器自己的宿主类型如果重写了 runPre，也要挂。同一次 mvRunPre 内的重复进入由 pass 计数去掉（见 AIActor.StepFromHost）。
        Assembly[] assemblies =
        {
            typeof(M2Attackable).Assembly, typeof(M2EventItem).Assembly, typeof(NelEnemy).Assembly,
            typeof(AIStepPatches).Assembly,
        };
        foreach (Assembly assembly in assemblies.Distinct())
        {
            foreach (Type type in CLAPI.Types.Of(assembly))
            {
                if (!typeof(M2Attackable).IsAssignableFrom(type) && !typeof(M2EventItem).IsAssignableFrom(type)) continue;
                MethodInfo? method = FindRunPre(type);
                if (method == null) continue;
                try
                {
                    harmony.Patch(method, postfix: postfix);
                    patchedRunPre.Add(type);
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, $"CradleLoader.AI step patch on {type.FullName}.runPre");
                }
            }
        }
    }

    static MethodInfo? FindRunPre(Type type)
    {
        // 抽象类型不能跳过：M2Attackable、NelEnemy 都是抽象的，没重写 runPre 的子类走的就是它们的。
        if (type.ContainsGenericParameters) return null;
        foreach (MethodInfo method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public |
                                                      BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
        {
            if (method.Name == "runPre" && method.GetParameters().Length == 0 && !method.IsAbstract) return method;
        }
        return null;
    }

    static void BeginPass() => pass++;

    static void AfterRunPre(M2Mover __instance, MethodBase __originalMethod)
    {
        try
        {
            if (!IsOwnerRunPre(__instance, __originalMethod)) return;
            AIActorRegistry.StepHost(__instance, pass);
        }
        catch (Exception ex)
        {
            CLAPI.Errors.Report(ex, "CradleLoader.AI step");
        }
    }

    /// <summary>当前这次 runPre 返回的是不是运行时类型链上最派生的那个挂了补丁的 runPre。</summary>
    static bool IsOwnerRunPre(M2Mover host, MethodBase originalMethod)
    {
        Type runtime = host.GetType();
        if (!owners.TryGetValue(runtime, out Type? owner))
        {
            owner = FindOwner(runtime);
            owners[runtime] = owner;
        }
        return owner != null && originalMethod.DeclaringType == owner;
    }

    static Type? FindOwner(Type runtime)
    {
        for (Type? type = runtime; type != null; type = type.BaseType)
            if (patchedRunPre.Contains(type)) return type;
        return null;
    }
}
