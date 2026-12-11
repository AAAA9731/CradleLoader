using HarmonyLib;
using nel;

namespace CradleLoader.API.Patch
{
    [HarmonyPatch(typeof(NightController), nameof(NightController.weatherShuffle))]
    internal static class Patch_NightController_WeatherOverride
    {
        static bool Prefix(NightController __instance) => !WeatherOverrideRuntime.IsActive(__instance);
    }
}
