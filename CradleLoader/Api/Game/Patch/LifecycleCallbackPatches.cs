using HarmonyLib;
using nel;
using PixelLiner.PixelLinerLib;
using CradleLoader.API;

namespace CradleLoader.API.Patch
{
    /// <summary>
    /// The single entry for a world (re)start: both entering the game scene (<c>SceneGame.runIRD</c>) and loading from the game menu (<c>UiGameMenu</c>) go through it.
    /// It first calls <c>COOK.initGameScene</c> to load (falling back to a new game on failure), and for a new game adds <c>PRNoel.newGame</c> and plugin slot recalculation,
    /// so it hooks its postfix, where the world's data (save, inventory) is in place; the map opens asynchronously afterwards, see <c>MapChanged</c>.
    /// The player object (<c>PlayerNoel</c>) is built but not yet on a map (<c>prepareUP</c> also comes later), so <c>CurrentPlayer</c> is <c>null</c> at this point.
    /// <c>__result</c> is the result of <c>initGameScene</c>: <c>true</c> when the load succeeded.
    /// Before entering the scene the game calls <c>COOK.newGame</c> once to clear state; that is not a "start", so nothing hooks it.
    /// </summary>
    [HarmonyPatch(typeof(SceneGame), nameof(SceneGame.restartGameSceneASync))]
    internal static class Patch_SceneGame_restartGameSceneASync_World
    {
        /// <summary>
        /// Fallback: the old world has usually already ended in <see cref="Patch_NelM2DBase_restartGame_World"/> (<c>WorldEnding</c> is published only once);
        /// this guards paths that restart without going through <c>restartGame</c>.
        /// </summary>
        [HarmonyPrefix]
        static void Prefix() => GameSessionRuntime.WorldEnding();

        [HarmonyPostfix]
        static void Postfix(bool __result) => GameSessionRuntime.WorldStarted(__result);
    }

    /// <summary>
    /// When loading from the game menu, vanilla (<c>UiGameMenu</c>) first calls <c>restartGame()</c>, which already does <c>changeMap(null)</c> and <c>COOK.newGame</c> to clear the old world,
    /// and only then <c>restartGameSceneASync</c>, so the old world must end here, before vanilla acts (it does not go through <c>NelM2DBase.destruct</c>).
    /// Retrying after game over (<c>UiGO</c>) calls <c>restartGame(clear_gameover: false)</c>; the world remains, so it does not count as ending.
    /// </summary>
    [HarmonyPatch(typeof(NelM2DBase), nameof(NelM2DBase.restartGame), new[] { typeof(bool) })]
    internal static class Patch_NelM2DBase_restartGame_World
    {
        [HarmonyPrefix]
        static void Prefix(bool clear_gameover)
        {
            if (clear_gameover)
            {
                GameSessionRuntime.WorldEnding();
            }
        }
    }

    /// <summary>World unload (back to title, M2D rebuild).</summary>
    [HarmonyPatch(typeof(NelM2DBase), nameof(NelM2DBase.destruct), new[] { typeof(bool) })]
    internal static class Patch_NelM2DBase_destruct_World
    {
        [HarmonyPrefix]
        static void Prefix() => GameSessionRuntime.WorldEnding();
    }

    /// <summary>The single "save binary -&gt; memory" entry; when <c>__result == false</c>, <c>COOK.load_failure_announce</c> holds the failure reason.</summary>
    [HarmonyPatch(typeof(COOK), nameof(COOK.readBinaryContent), new[] { typeof(ByteArray), typeof(SVD.sFile), typeof(NelM2DBase) })]
    internal static class Patch_COOK_readBinaryContent_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(bool __result, SVD.sFile Sf)
        {
            if (__result)
            {
                return;
            }

            int slot = Sf?.index ?? -1;
            string reason = COOK.load_failure_announce;
            GameCallbackChannels.SaveFailed.Publish(() => new SaveFailedEventArgs(slot, string.IsNullOrEmpty(reason) ? null : reason));
        }
    }

    /// <summary>The return value is the final answer on whether the save was written: <c>null</c> on success, a non-empty string is the failure reason.</summary>
    [HarmonyPatch(typeof(SVD), nameof(SVD.saveBinary), new[] { typeof(SVD.sFile), typeof(ByteArray) })]
    internal static class Patch_SVD_saveBinary_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(string __result, SVD.sFile Sf)
        {
            int slot = Sf?.index ?? -1;
            bool succeeded = __result == null;
            GameCallbackChannels.SaveWritten.Publish(() => new SaveWrittenEventArgs(slot, succeeded));
        }
    }

    /// <summary>Wraps the whole autosave flow and publishes only a coarse completion event; the disk write is handled by the <c>saveBinary</c> patch.</summary>
    [HarmonyPatch(typeof(COOK), nameof(COOK.autoSave), new[] { typeof(NelM2DBase), typeof(bool), typeof(bool) })]
    internal static class Patch_COOK_autoSave_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(UILogRow __result)
        {
            bool succeeded = __result != null && COOK.save_failure_announce == "";
            GameCallbackChannels.AutosaveCompleted.Publish(() => new AutosaveCompletedEventArgs(succeeded));
        }
    }
}
