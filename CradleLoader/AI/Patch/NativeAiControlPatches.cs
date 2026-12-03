#nullable enable
using HarmonyLib;
using nel;
using m2d;

namespace CradleLoader.AI;

/// <summary>Only suppresses the native decision writer while an explicit CradleLoader behavior is enabled.</summary>
[HarmonyPatch(typeof(NAI), nameof(NAI.consider), new[] { typeof(float), typeof(float) })]
internal static class Patch_NAI_Consider
{
    static bool Prefix(NAI __instance)
        => !AIActorRegistry.Controls(__instance.En as M2Attackable);
}

[HarmonyPatch(typeof(CityCasterAITD), nameof(CityCasterAITD.consider))]
internal static class Patch_CityCasterAITD_Consider
{
    static bool Prefix(CityCasterAITD __instance, ref string? __result)
    {
        if (!AIActorRegistry.Controls(__instance.Mv as M2Attackable)) return true;
        __result = null;
        return false;
    }
}
