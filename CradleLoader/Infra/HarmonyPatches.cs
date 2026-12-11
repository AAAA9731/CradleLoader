using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace CradleLoader.Infra
{
    /// <summary>Installs annotated Harmony patch classes independently so one failing class does not stop the scan.</summary>
    public static class HarmonyPatches
    {
        /// <summary>Applies the loadable patch classes in the assembly under the supplied Harmony owner. The caller owns logging and unpatching.</summary>
        public static HarmonyPatchResult Apply(Harmony harmony, Assembly assembly)
        {
            if (harmony == null) throw new ArgumentNullException(nameof(harmony));
            if (assembly == null) throw new ArgumentNullException(nameof(assembly));
            int applied = 0;
            var failures = new List<HarmonyPatchFailure>();
            foreach (Type type in CLAPI.Types.Of(assembly))
            {
                try
                {
                    if (harmony.CreateClassProcessor(type).Patch()?.Count > 0) applied++;
                }
                catch (Exception ex)
                {
                    failures.Add(new HarmonyPatchFailure(type, ex));
                }
            }
            return new HarmonyPatchResult(applied, failures.AsReadOnly());
        }
    }

    /// <summary>Result of scanning one assembly for Harmony patches.</summary>
    public sealed class HarmonyPatchResult
    {
        internal HarmonyPatchResult(int appliedClassCount, IReadOnlyList<HarmonyPatchFailure> failures)
        {
            AppliedClassCount = appliedClassCount;
            Failures = failures;
        }

        /// <summary>Number of patch classes that returned at least one patched method.</summary>
        public int AppliedClassCount { get; }
        /// <summary>Patch classes whose processor threw. A failed class may have applied some of its methods before throwing.</summary>
        public IReadOnlyList<HarmonyPatchFailure> Failures { get; }
    }

    /// <summary>The patch class and the exception reported by Harmony.</summary>
    public sealed class HarmonyPatchFailure
    {
        internal HarmonyPatchFailure(Type patchClass, Exception exception)
        {
            PatchClass = patchClass;
            Exception = exception;
        }

        /// <summary>The class whose patch processor threw.</summary>
        public Type PatchClass { get; }
        /// <summary>The exception raised by the patch processor.</summary>
        public Exception Exception { get; }
    }
}
