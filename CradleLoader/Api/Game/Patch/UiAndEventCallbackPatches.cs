using HarmonyLib;
using evt;
using nel.gm;
using CradleLoader.API;

namespace CradleLoader.API.Patch
{
    /// <summary>纯通知，不改变行为；与世界暂停的 transpiler 补丁类独立叠加在同一方法上。</summary>
    [HarmonyPatch(typeof(UiGameMenu), nameof(UiGameMenu.activate))]
    internal static class Patch_UiGameMenu_activate_Notify
    {
        [HarmonyPostfix]
        static void Postfix(UiGameMenu __instance) => GameCallbackPublishers.GameMenuOpened(__instance);
    }

    /// <summary>菜单关闭。</summary>
    [HarmonyPatch(typeof(UiGameMenu), nameof(UiGameMenu.deactivate))]
    internal static class Patch_UiGameMenu_deactivate_Notify
    {
        [HarmonyPostfix]
        static void Postfix(UiGameMenu __instance) => GameCallbackPublishers.GameMenuClosed(__instance);
    }

    /// <summary>
    /// 事件真正开始运行时记账。挂在 <c>EV.listenerOpen</c> 的后缀上：它只被 <c>evStart</c> 调用，位于 open 与开场监听都成功之后、
    /// <c>evRun</c> 之前。不挂在 <c>evStart</c> 后缀上，是因为很短的事件可能在 <c>evStart</c> 内部就跑完并 <c>evEnd</c>，
    /// 那时后缀看到的 <c>curEv</c> 已经为空，Opened 与 Closed 都会丢。仅入栈但尚未启动的事件不提前发布。
    /// </summary>
    [HarmonyPatch(typeof(EV), "listenerOpen")]
    internal static class Patch_EV_listenerOpen_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(bool __result)
        {
            if (__result && EV.curEv != null)
            {
                GameEventRuntime.OnOpened(EV.curEv.name);
            }
        }
    }

    /// <summary><c>EV.evEnd</c> 是事件结束的唯一出口。</summary>
    [HarmonyPatch(typeof(EV), nameof(EV.evEnd))]
    internal static class Patch_EV_evEnd_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(bool _all, bool __result)
        {
            if (__result)
            {
                // _all 为真是"整栈强制收掉"，那不是正常演完。
                GameEventRuntime.OnClosed(!_all);
            }
        }
    }
}
