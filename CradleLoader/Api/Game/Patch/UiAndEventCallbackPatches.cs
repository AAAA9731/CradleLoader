using HarmonyLib;
using evt;
using nel.gm;
using CradleLoader.API;

namespace CradleLoader.API.Patch
{
    /// <summary>菜单打开完成。</summary>
    [HarmonyPatch(typeof(UiGameMenu), nameof(UiGameMenu.activate))]
    internal static class Patch_UiGameMenu_activate_Notify
    {
        [HarmonyPostfix]
        static void Postfix(UiGameMenu __instance)
        {
            Patch_UiGameMenu_deactivate_Notify.Open = true;
            GameCallbackChannels.GameMenuOpened.Publish(() => new GameMenuEventArgs(__instance));
        }
    }

    /// <summary>
    /// 菜单关闭。原版对已经关着的菜单也会调 <c>deactivate</c>，所以只在发过"打开"之后的第一次发"关闭"，保证一开一关成对。
    /// </summary>
    [HarmonyPatch(typeof(UiGameMenu), nameof(UiGameMenu.deactivate))]
    internal static class Patch_UiGameMenu_deactivate_Notify
    {
        /// <summary>发过 GameMenuOpened、还没发对应的 GameMenuClosed。</summary>
        internal static bool Open;

        [HarmonyPostfix]
        static void Postfix(UiGameMenu __instance)
        {
            if (!Open)
            {
                return;
            }

            Open = false;
            GameCallbackChannels.GameMenuClosed.Publish(() => new GameMenuEventArgs(__instance));
        }
    }

    /// <summary>
    /// 事件真正开始运行。挂在 <c>EV.listenerOpen</c> 的后缀上：它只被 <c>evStart</c> 调用，位于 open 与开场监听都成功之后、
    /// <c>evRun</c> 之前。不挂在 <c>evStart</c> 后缀上，是因为很短的事件可能在 <c>evStart</c> 内部就跑完并 <c>evEnd</c>，
    /// 那时后缀看到的 <c>curEv</c> 已经为空，Opened 与 Closed 都会丢。仅入栈但尚未启动的事件不提前发布。
    /// </summary>
    [HarmonyPatch(typeof(EV), "listenerOpen")]
    internal static class Patch_EV_listenerOpen_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(bool __result)
        {
            EvReader opened = EV.curEv;
            if (__result && opened != null)
            {
                Patch_EV_evEnd_Callbacks.Running = opened;
                GameCallbackChannels.EventOpened.Publish(() => new StoryEventArgs(opened));
            }
        }
    }

    /// <summary>
    /// <c>EV.evEnd</c> 是正在运行的事件结束的唯一出口。原版正常演完、<c>EV.evEnd</c> 被直接调用、事件切换，
    /// 走的都是同一个调用，从这里分不出"演完"还是"被停"，所以事件负荷里不带这个区分。
    /// 前缀记下结束前的当前事件：<c>evEnd</c> 跑完时 <c>curEv</c> 已经清空；没有当前事件时 <c>evEnd</c> 也返回 <c>true</c>，那不算一次结束。
    /// 只给发过 <c>EventOpened</c> 的那一个事件发 <c>EventClosed</c>：<c>evStart</c> 里开场检查没过就 <c>evEnd</c> 的事件从没开始过。
    /// </summary>
    [HarmonyPatch(typeof(EV), nameof(EV.evEnd))]
    internal static class Patch_EV_evEnd_Callbacks
    {
        /// <summary>发过 <c>EventOpened</c>、还没发 <c>EventClosed</c> 的事件；事件栈同一时刻只有一个在运行。</summary>
        internal static EvReader Running;

        [HarmonyPrefix]
        static void Prefix(out EvReader __state) => __state = EV.curEv;

        [HarmonyPostfix]
        static void Postfix(bool __result, EvReader __state)
        {
            if (!__result || __state == null || !ReferenceEquals(__state, Running))
            {
                return;
            }

            Running = null;
            GameCallbackChannels.EventClosed.Publish(() => new StoryEventArgs(__state));
        }
    }
}
