using HarmonyLib;
using nel;

namespace CradleLoader.API.Patch
{
    [HarmonyPatch(typeof(COOK), nameof(COOK.initGameScene), typeof(NelM2DBase))]
    internal static class Patch_CookTemporaryGameInitialization
    {
        static void Prefix() => TemporaryWorldRuntime.BeginGameInitialization();
        static void Finalizer() => TemporaryWorldRuntime.EndGameInitialization();
    }

    [HarmonyPatch(typeof(COOK), nameof(COOK.newGame), typeof(NelM2DBase), typeof(bool))]
    internal static class Patch_CookTemporaryFirstMap
    {
        static void Postfix(NelM2DBase __0) => TemporaryWorldRuntime.ApplyFirstMap(__0);
    }

    [HarmonyPatch(typeof(COOK), nameof(COOK.canSave))]
    internal static class Patch_CookCanSaveTemporary
    {
        static bool Prefix(ref bool __result)
        {
            if (!TemporaryWorldRuntime.IsActive) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(COOK), nameof(COOK.createNewSave), typeof(SVD.sFile), typeof(NelM2DBase), typeof(bool))]
    internal static class Patch_CookTemporaryManualSave
    {
        static bool Prefix() => !TemporaryWorldRuntime.IsActive;
    }

    [HarmonyPatch(typeof(COOK), nameof(COOK.autoSave), typeof(NelM2DBase), typeof(bool), typeof(bool))]
    internal static class Patch_CookTemporaryAutosave
    {
        static bool Prefix(ref UILogRow __result)
        {
            if (!TemporaryWorldRuntime.IsActive) return true;
            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(SceneGame), nameof(SceneGame.OnDestroy))]
    internal static class Patch_SceneGameTemporaryWorldEnd
    {
        static void Finalizer() => TemporaryWorldRuntime.End();
    }
}
