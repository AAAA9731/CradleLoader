using HarmonyLib;
using nel;
using PixelLiner.PixelLinerLib;
using CradleLoader.API;

namespace CradleLoader.API.Patch
{
    /// <summary>
    /// 世界（重新）开始的唯一入口：进游戏场景时（<c>SceneGame.runIRD</c>）和在游戏菜单里读档时（<c>UiGameMenu</c>）都走它。
    /// 它先调 <c>COOK.initGameScene</c> 读档（失败就落回新游戏），新游戏时再补上 <c>PRNoel.newGame</c> 与插件槽位重算，
    /// 所以挂在它的后缀上，世界的数据（存档、背包、玩家）此时都已就位；地图随后异步打开，见 <c>MapChanged</c>。
    /// <c>__result</c> 就是 <c>initGameScene</c> 的结果：读档成功为 <c>true</c>。
    /// 进场景前原版会先调一次 <c>COOK.newGame</c> 清状态，那不是一次"开始"，不挂在它上面。
    /// </summary>
    [HarmonyPatch(typeof(SceneGame), nameof(SceneGame.restartGameSceneASync))]
    internal static class Patch_SceneGame_restartGameSceneASync_World
    {
        /// <summary>在游戏菜单里读档时，旧世界在这里结束（不经过 <c>NelM2DBase.destruct</c>）。</summary>
        [HarmonyPrefix]
        static void Prefix() => GameSessionRuntime.WorldEnding();

        [HarmonyPostfix]
        static void Postfix(bool __result) => GameSessionRuntime.WorldStarted(__result);
    }

    /// <summary>世界卸载（回标题、重建 M2D）。</summary>
    [HarmonyPatch(typeof(NelM2DBase), nameof(NelM2DBase.destruct), new[] { typeof(bool) })]
    internal static class Patch_NelM2DBase_destruct_World
    {
        [HarmonyPrefix]
        static void Prefix() => GameSessionRuntime.WorldEnding();
    }

    /// <summary>"存档二进制 -&gt; 内存"唯一入口；<c>__result == false</c> 时 <c>COOK.load_failure_announce</c> 带失败原因。</summary>
    [HarmonyPatch(typeof(COOK), "readBinaryContent", new[] { typeof(ByteArray), typeof(SVD.sFile), typeof(NelM2DBase) })]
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

    /// <summary>返回值是存档写入成败的最终答案：<c>null</c> 为成功，非空字符串是失败原因。</summary>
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

    /// <summary>包了整套自动存档流程，只发粗粒度完成事件；写盘那一步由 <c>saveBinary</c> 的补丁负责。</summary>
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
