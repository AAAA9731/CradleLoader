namespace CradleLoader.Localization
{
    /// <summary>
    /// CradleLoader 自己那几条设置项文案的内置翻译，写在代码里而非 <c>.plang</c>：
    /// 设置项在 <c>Plugin.Awake</c> 绑定配置文件时就要查表（写进 <c>.cfg</c> 注释），早于 <c>.plang</c> 在 <c>Start</c> 才生效的注册。
    /// </summary>
    internal static class CLStrings
    {
        /// <summary>key 前缀。带 <c>cl.</c> 是为了和模组自己的 key 分开，不会互相顶掉。</summary>
        const string P = "cl.settings.";

        internal const string TitleVersionLine = "&" + P + "title_version";
        internal const string TitleVersionLineDesc = "&" + P + "title_version.desc";
        internal const string ErrorNotice = "&" + P + "error_notice";
        internal const string ErrorNoticeDesc = "&" + P + "error_notice.desc";
        internal const string BlockVanillaErrorPopup = "&" + P + "block_vanilla_error_popup";
        internal const string BlockVanillaErrorPopupDesc = "&" + P + "block_vanilla_error_popup.desc";
        internal const string ModsPage = "&" + P + "mods_page";
        internal const string ModsPageDesc = "&" + P + "mods_page.desc";
        internal const string ModsPageBack = "&" + P + "mods_page.back";
        internal const string ResetLoader = "&" + P + "reset_loader";

        /// <summary>
        /// 产品名的本地化 key（不带 <c>&amp;</c>）。中文显示"摇篮模组"，其它语言保持 CradleLoader。
        /// 注册进 <see cref="LocalizationAPI"/> 后原版查表（<c>TX.getTX</c>）也查得到，原版控件可直接写 <c>&amp;&amp;cl_name</c>。
        /// 原版解析 <c>&amp;&amp;key</c> 时 key 只认字母、数字和下划线，遇到别的字符就截断，所以这里不能用点号。
        /// </summary>
        internal const string NameKey = "cl_name";

        /// <summary>产品名的 <c>&amp;</c> 形式，可直接填进设置分区标题等支持本地化键的位置。</summary>
        internal const string Name = "&" + NameKey;

        /// <summary>按当前游戏语言求值后的产品名。</summary>
        internal static string ProductName => CLAPI.Localization.Text(Name);
        internal const string ResetMods = "&" + P + "reset_mods";

        static bool registered;

        /// <summary>由 <c>Plugin.Awake</c> 调一次，须早于设置项扫描（<c>Plugin.Start</c>）以便绑定配置文件时表里已有文案。</summary>
        internal static void Register()
        {
            if (registered)
            {
                return;
            }

            registered = true;

            LocalizationAPI loc = CLAPI.Localization;

            // 产品名：玩家在游戏里看到的 CradleLoader 一律走这条翻译。
            loc.Register(NameKey, new LocalizedText("CradleLoader")
            {
                ["zh"] = "摇篮模组",
                ["zh-tc"] = "搖籃模組",
            });

            // 设置界面第一页底部进入模组设置页的按钮，也是该页的标题。
            loc.Register(P + "mods_page", new LocalizedText("Mod settings")
            {
                ["zh"] = "模组设置",
                ["zh-tc"] = "模組設定",
                ["ja"] = "MODの設定",
            });

            loc.Register(P + "mods_page.desc", new LocalizedText("Settings of CradleLoader and the installed mods, listed by mod.")
            {
                ["zh"] = "摇篮模组和已安装模组的设置，按模组分开列出。",
                ["zh-tc"] = "搖籃模組和已安裝模組的設定，按模組分開列出。",
                ["ja"] = "CradleLoader と導入済みMODの設定を、MODごとに表示します。",
            });

            loc.Register(P + "mods_page.back", new LocalizedText("Back")
            {
                ["zh"] = "返回",
                ["zh-tc"] = "返回",
                ["ja"] = "もどる",
            });

            // 设置界面"恢复初始设置"弹窗里追加的两个勾选项。
            loc.Register(P + "reset_loader", new LocalizedText("CradleLoader settings")
            {
                ["zh"] = "摇篮模组设置",
                ["ja"] = "CradleLoader の設定",
            });

            loc.Register(P + "reset_mods", new LocalizedText("Mod settings")
            {
                ["zh"] = "模组设置",
                ["ja"] = "MODの設定",
            });

            loc.Register(P + "title_version", new LocalizedText("Version line on title screen")
            {
                ["zh"] = "标题画面版本行",
                ["ja"] = "タイトル画面のバージョン表記",
            });

            loc.Register(P + "title_version.desc", new LocalizedText(
                "Show a \"CradleLoader vX.Y.Z\" line under the game version on the title screen.\n"
                + "Hiding it changes nothing else.")
            {
                ["zh"] = "在标题画面的游戏版本号下面显示一行 \"摇篮模组 vX.Y.Z\"。\n"
                       + "关掉只是不显示这一行，别的不受影响。",
                ["ja"] = "タイトル画面のバージョン表記の下に「CradleLoader vX.Y.Z」を表示します。\n"
                       + "オフにしても表示が消えるだけです。",
            });

            loc.Register(P + "error_notice", new LocalizedText("Show error notice")
            {
                ["zh"] = "提示运行中的错误",
                ["ja"] = "エラーを通知",
            });

            loc.Register(P + "error_notice.desc", new LocalizedText(
                "When mods hit errors during this run, list them on the title screen.\n"
                + "The details are written to BepInEx/LogOutput.log either way.")
            {
                ["zh"] = "本次运行中模组出错时，在标题画面列出来。\n"
                       + "无论开关，详情都会写进 BepInEx/LogOutput.log。",
                ["ja"] = "今回の実行中にMODでエラーが発生した場合、タイトル画面に一覧を表示します。\n"
                       + "詳細はどちらでも BepInEx/LogOutput.log に出力されます。",
            });

            loc.Register(P + "block_vanilla_error_popup", new LocalizedText("Block vanilla error popup")
            {
                ["zh"] = "拦截原版错误弹窗",
                ["zh-tc"] = "攔截原版錯誤彈窗",
                ["ja"] = "本編のエラー通知を止める",
            });

            loc.Register(P + "block_vanilla_error_popup.desc", new LocalizedText(
                "Don't show the game's own \"errors in the previous run\" popup on the title screen.\n"
                + "The game's log files are still written; save-data and sound-driver errors still pop up.")
            {
                ["zh"] = "进标题画面时不再弹原版的\"上次运行出过错误\"告知框。\n"
                       + "原版日志照常写；读存档出错、声音驱动出错的告知照常弹。",
                ["zh-tc"] = "進標題畫面時不再彈原版的「上次執行出過錯誤」告知框。\n"
                          + "原版日誌照常寫入；讀取存檔出錯、聲音驅動出錯的告知照常彈出。",
                ["ja"] = "タイトル画面で本編の「前回のプレイでエラーが発生しました」通知を表示しません。\n"
                       + "本編のログは通常どおり書き出されます。セーブデータやサウンドドライバのエラー通知は表示されます。",
            });
        }
    }
}
