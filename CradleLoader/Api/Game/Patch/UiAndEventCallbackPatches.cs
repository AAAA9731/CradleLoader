using HarmonyLib;
using evt;
using nel.gm;
using CradleLoader.API;

namespace CradleLoader.API.Patch
{
    /// <summary>Menu finished opening.</summary>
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
    /// Menu closed. Vanilla also calls <c>deactivate</c> on an already closed menu, so "closed" is published only the first time after an "opened", keeping them paired.
    /// </summary>
    [HarmonyPatch(typeof(UiGameMenu), nameof(UiGameMenu.deactivate))]
    internal static class Patch_UiGameMenu_deactivate_Notify
    {
        /// <summary>GameMenuOpened published, matching GameMenuClosed not yet.</summary>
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
    /// The event actually starts running. Hooks the postfix of <c>EV.listenerOpen</c>: it is called only by <c>evStart</c>, after open and the opening listeners succeed and
    /// before <c>evRun</c>. Not hooked on the <c>evStart</c> postfix because a very short event may finish and <c>evEnd</c> inside <c>evStart</c>,
    /// by which time the postfix sees <c>curEv</c> empty and both Opened and Closed would be lost. Events only pushed on the stack but not started are not published early.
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
    /// <c>EV.evEnd</c> is the only exit for a running event to end. Vanilla finishing normally, <c>EV.evEnd</c> being called directly, and event switching
    /// all go through the same call, so "finished" and "stopped" cannot be told apart here, and the event payload carries no such distinction.
    /// The prefix records the current event before ending: <c>curEv</c> is already cleared once <c>evEnd</c> finishes; with no current event <c>evEnd</c> also returns <c>true</c>, which does not count as an end.
    /// <c>EventClosed</c> is published only for the one event that got <c>EventOpened</c>: an event that <c>evStart</c> ends with <c>evEnd</c> after failing its opening check never started.
    /// </summary>
    [HarmonyPatch(typeof(EV), nameof(EV.evEnd))]
    internal static class Patch_EV_evEnd_Callbacks
    {
        /// <summary>The event that got <c>EventOpened</c> but not yet <c>EventClosed</c>; only one event on the event stack runs at a time.</summary>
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
