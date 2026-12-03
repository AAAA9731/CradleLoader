using HarmonyLib;
using nel.title;

namespace CradleLoader.Title.Patch
{
    /// <summary>
    /// 把 <see cref="TitleOverlays"/>（CradleLoader 的一次性标题告知页）接入原版"进标题菜单前先弹告知框"的闸门：
    /// <c>errorAnnounceBox</c> 返回 true 时顶部按钮行不会激活，本补丁在原版没有告知要弹时接管返回值，
    /// 让 CradleLoader 告知页占住同一个位置。
    /// 另外按设置 <see cref="Settings.CLSettings.BlockVanillaErrorPopup"/>（默认开）拦掉原版"上次运行出过错误"的告知（<c>_debug.txt</c> 里 <c>announce 1</c> 时才有）：
    /// 装了模组之后几乎每次启动都有错误记进原版日志，这个告知每次进游戏都弹，且不分是谁的错；本次运行的模组错误由 <see cref="CLErrorNotice"/> 按模组列出。
    /// 存档读取出错、声音驱动出错等其余原版告知照常弹。
    /// </summary>
    [HarmonyPatch(typeof(SceneTitleTemp), nameof(SceneTitleTemp.errorAnnounceBox))]
    internal static class Patch_SceneTitleTemp_errorAnnounceBox
    {
        [HarmonyPrefix]
        static void Prefix()
        {
            string path = XX.Logger.error_occur_path;
            if (path == null || !Settings.CLSettings.BlockVanillaErrorPopup)
            {
                return;
            }

            // 原版告知看的就是这一项（另有 COOK.error_loaded_index 是存档读取出错，不碰）；清掉之后原版只当没有上次的错误。
            XX.Logger.error_occur_path = null;
            XX.Logger.loaded_file_error_flag = XX.Logger.ERRORFLAG.NONE;
            Plugin.Logger.LogInfo($"[CradleLoader.Title] Skipped the vanilla \"errors in the previous run\" notice; the vanilla log is kept at {path}");
        }

        [HarmonyPostfix]
        static void Postfix(SceneTitleTemp __instance, bool switch_to_top_state, ref bool __result)
        {
            // 原版已有告知框要弹，先让它弹完，之后再走一次本闸门才轮到 CradleLoader 的告知页。
            if (__result)
            {
                return;
            }

            // switch_to_top_state: true 的调用点是把状态机拨回 TOP，不是放行询问，不能接管。
            if (switch_to_top_state || __instance.state != SceneTitleTemp.STATE.TOP)
            {
                return;
            }

            if (TitleOverlays.Gate(__instance))
            {
                __result = true;
            }
        }
    }
}
