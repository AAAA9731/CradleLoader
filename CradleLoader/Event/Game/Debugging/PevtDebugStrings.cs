using CradleLoader.Localization;

namespace CradleLoader.Event.Game.Debugging
{
    /// <summary>调试页设置项的内置文案。写法见 <see cref="BuiltinTexts"/>。</summary>
    internal static class PevtDebugStrings
    {
        internal const string Group = "&&cl_event_settings_group";
        internal const string DebugPage = "&&cl_event_settings_debug_page";
        internal const string DebugPageDesc = "&&cl_event_settings_debug_page_desc";

        /// <summary>登记本表文案，由 <see cref="BuiltinTexts.RegisterAll"/> 调用。</summary>
        internal static void Register(LocalizationAPI loc)
        {
            loc.Register(Group, "Events (PEVT)",
                zh: "事件（PEVT）",
                zhTc: "事件（PEVT）",
                ja: "イベント（PEVT）");

            loc.Register(DebugPage, "PEVT debug page",
                zh: "PEVT 调试页",
                zhTc: "PEVT 偵錯頁面",
                ja: "PEVT デバッグページ");

            loc.Register(DebugPageDesc,
                "Enable the in-game PEVT debug page: call stack, variables, coroutines, ownership "
                + "tree, source and the event registry of the running event.\n"
                + "For mod authors — leave it off while playing.",
                zh: "启用游戏内的 PEVT 调试页：查看当前事件的调用栈、变量、协程、所有权树、源码与事件注册表。\n"
                    + "这是给模组作者用的，平时玩请保持关闭。",
                zhTc: "啟用遊戲內的 PEVT 偵錯頁面：查看目前事件的呼叫堆疊、變數、協程、擁有權樹、原始碼與事件註冊表。\n"
                    + "這是給模組作者用的，平時遊玩請保持關閉。",
                ja: "ゲーム内の PEVT デバッグページを有効にします：実行中イベントのコールスタック、変数、"
                    + "コルーチン、所有権ツリー、ソース、イベント登録表を確認できます。\n"
                    + "MOD制作者向けです。通常プレイではオフのままに。");
        }
    }
}
