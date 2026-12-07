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
/// Step entry of behavior trees: a postfix on the <c>runPre</c> declared by each host type; the step amount is the host's own TS (<c>M2Mover.TS</c>).
/// Steps only when the most derived patched <c>runPre</c> in the runtime type chain returns: when a subclass runPre calls <c>base.runPre()</c>,
/// the base postfix returns before the subclass state machine and is skipped, so the tree steps after the host's state machine for the frame.
/// The game's <c>Map2d.mvRunPre</c> calls runPre one by one; with host TS 0 (paused) <see cref="AIActor"/> does not step, so pause and slow motion match vanilla.
/// </summary>
internal static class AIStepPatches
{
    static long pass;
    static bool applied;

    /// <summary>Types whose runPre postfix was patched successfully.</summary>
    static readonly HashSet<Type> patchedRunPre = new HashSet<Type>();

    /// <summary>Runtime type → type owning the runPre used for stepping (the first patched one up the base chain), or null.</summary>
    static readonly Dictionary<Type, Type?> owners = new Dictionary<Type, Type?>();

    internal static void Apply()
    {
        if (applied) return;
        applied = true;

        var harmony = new Harmony("CradleLoader.AI.Step");
        harmony.Patch(AccessTools.Method(typeof(Map2d), nameof(Map2d.mvRunPre)), prefix: new HarmonyMethod(typeof(AIStepPatches), nameof(BeginPass)));

        var postfix = new HarmonyMethod(typeof(AIStepPatches), nameof(AfterRunPre));
        // Subclasses may override runPre without calling base, so every host type that declares runPre is patched separately.
        // The loader's own host types that override runPre must be patched too. Re-entry within one mvRunPre is filtered by the pass counter (see AIActor.StepFromHost).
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
        // Abstract types cannot be skipped: M2Attackable and NelEnemy are abstract, and subclasses that do not override runPre use theirs.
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

    /// <summary>Whether this runPre return is the most derived patched runPre in the runtime type chain.</summary>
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
