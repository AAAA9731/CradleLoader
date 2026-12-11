namespace CradleLoader.Localization
{
    /// <summary>
    /// Built-in strings for CradleLoader's own settings, the mod settings page, the "Reset to default settings" dialog and the product name. See <see cref="BuiltinTexts"/> for the pattern.
    /// </summary>
    internal static class CLStrings
    {
        /// <summary>
        /// Product name. Simplified and Traditional Chinese show the Chinese name; other languages keep CradleLoader.
        /// Once in the string table the game's lookup (<c>TX.getTX</c>) finds it too, so vanilla controls can use this constant directly.
        /// </summary>
        internal const string Name = "&&cl_name";

        internal const string TitleVersionLine = "&&cl_settings_title_version";
        internal const string TitleVersionLineDesc = "&&cl_settings_title_version_desc";
        internal const string ErrorNotice = "&&cl_settings_error_notice";
        internal const string ErrorNoticeDesc = "&&cl_settings_error_notice_desc";
        internal const string UpdateCheck = "&&cl_settings_update_check";
        internal const string UpdateCheckDesc = "&&cl_settings_update_check_desc";
        internal const string BlockVanillaErrorPopup = "&&cl_settings_block_vanilla_error_popup";
        internal const string BlockVanillaErrorPopupDesc = "&&cl_settings_block_vanilla_error_popup_desc";
        internal const string ResStrictMode = "&&cl_settings_res_strict";
        internal const string ResStrictModeDesc = "&&cl_settings_res_strict_desc";
        internal const string ResFrameBudget = "&&cl_settings_res_frame_budget";
        internal const string ResFrameBudgetDesc = "&&cl_settings_res_frame_budget_desc";
        internal const string ModsPage = "&&cl_settings_mods_page";
        internal const string ModsPageDesc = "&&cl_settings_mods_page_desc";
        internal const string ModsPageBack = "&&cl_settings_mods_page_back";
        internal const string ResetLoader = "&&cl_settings_reset_loader";
        internal const string DevConsole = "&&cl_settings_dev_console";
        internal const string DevConsoleDesc = "&&cl_settings_dev_console_desc";
        internal const string DevConsoleKey = "&&cl_settings_dev_console_key";
        internal const string DevConsoleKeyDesc = "&&cl_settings_dev_console_key_desc";
        internal const string DevConsoleLog = "&&cl_settings_dev_console_log";
        internal const string DevConsoleLogDesc = "&&cl_settings_dev_console_log_desc";
        internal const string DevConsoleLogOff = "&&cl_settings_dev_console_log_off";
        internal const string DevConsoleLogErrors = "&&cl_settings_dev_console_log_errors";
        internal const string DevConsoleLogWarnings = "&&cl_settings_dev_console_log_warnings";
        internal const string DevConsoleLogAll = "&&cl_settings_dev_console_log_all";
        internal const string ResetMods = "&&cl_settings_reset_mods";

        /// <summary>Product name evaluated in the current game language.</summary>
        internal static string ProductName => CLAPI.Localization.Text(Name);

        /// <summary>Registers this table's strings; called by <see cref="BuiltinTexts.RegisterAll"/>.</summary>
        internal static void Register(LocalizationAPI loc)
        {
            // Product name: every CradleLoader the player sees in game goes through this translation.
            loc.Register(Name, "CradleLoader",
                zh: "摇篮模组",
                zhTc: "搖籃模組",
                ja: "CradleLoader");

            // Button at the bottom of the first settings page that opens the mod settings page; also that page's title.
            loc.Register(ModsPage, "Mod settings",
                zh: "模组设置",
                zhTc: "模組設定",
                ja: "MODの設定");

            loc.Register(ModsPageDesc, "Settings of CradleLoader and the installed mods, listed by mod.",
                zh: "摇篮模组和已安装模组的设置，按模组分开列出。",
                zhTc: "搖籃模組與已安裝模組的設定，依模組分開列出。",
                ja: "CradleLoader と導入済みMODの設定を、MODごとに表示します。");

            loc.Register(ModsPageBack, "Back",
                zh: "返回",
                zhTc: "返回",
                ja: "もどる");

            // The two checkboxes added to the settings "Reset to default settings" dialog.
            loc.Register(ResetLoader, "CradleLoader settings",
                zh: "摇篮模组设置",
                zhTc: "搖籃模組設定",
                ja: "CradleLoader の設定");

            loc.Register(ResetMods, "Mod settings",
                zh: "模组设置",
                zhTc: "模組設定",
                ja: "MODの設定");

            loc.Register(TitleVersionLine, "Version line on title screen",
                zh: "标题画面版本行",
                zhTc: "標題畫面版本資訊",
                ja: "タイトル画面のバージョン表記");

            loc.Register(TitleVersionLineDesc,
                "Show a \"CradleLoader vX.Y.Z\" line under the game version on the title screen.\n"
                + "Hiding it changes nothing else.",
                zh: "在标题画面的游戏版本号下面显示一行 \"摇篮模组 vX.Y.Z\"。\n"
                    + "关掉只是不显示这一行，别的不受影响。",
                zhTc: "在標題畫面的遊戲版本號下方顯示一行「搖籃模組 vX.Y.Z」。\n"
                    + "關閉只是不顯示這一行，其他不受影響。",
                ja: "タイトル画面のバージョン表記の下に「CradleLoader vX.Y.Z」を表示します。\n"
                    + "オフにしても表示が消えるだけです。");

            loc.Register(ErrorNotice, "Show error notice",
                zh: "提示运行中的错误",
                zhTc: "提示執行中的錯誤",
                ja: "エラーを通知");

            loc.Register(ErrorNoticeDesc,
                "When mods hit errors during this run, list them on the title screen.\n"
                + "The details are written to BepInEx/LogOutput.log either way.",
                zh: "本次运行中模组出错时，在标题画面列出来。\n"
                    + "无论开关，详情都会写进 BepInEx/LogOutput.log。",
                zhTc: "本次執行中模組發生錯誤時，在標題畫面列出來。\n"
                    + "無論開啟與否，詳細內容都會寫入 BepInEx/LogOutput.log。",
                ja: "今回の実行中にMODでエラーが発生した場合、タイトル画面に一覧を表示します。\n"
                    + "詳細はどちらでも BepInEx/LogOutput.log に出力されます。");

            loc.Register(UpdateCheck, "Check for updates",
                zh: "检查更新",
                zhTc: "檢查更新",
                ja: "アップデートを確認");

            loc.Register(UpdateCheckDesc,
                "At startup, look up the latest CradleLoader version online and show a notice on the title screen when a newer one is out.\n"
                + "Only the version file is downloaded; nothing is installed automatically. Takes effect next launch.",
                zh: "启动时联网查询摇篮模组的最新版本，有新版本时在标题画面提示。\n"
                    + "只读取版本信息，不会自动下载或安装。下次启动生效。",
                zhTc: "啟動時連網查詢搖籃模組的最新版本，有新版本時在標題畫面提示。\n"
                    + "只讀取版本資訊，不會自動下載或安裝。下次啟動生效。",
                ja: "起動時にオンラインで CradleLoader の最新バージョンを確認し、新しいバージョンがあればタイトル画面で通知します。\n"
                    + "バージョン情報を読み込むだけで、自動でダウンロードやインストールは行いません。次回起動時から有効です。");

            loc.Register(BlockVanillaErrorPopup, "Block vanilla error popup",
                zh: "拦截原版错误弹窗",
                zhTc: "攔截原版錯誤彈出視窗",
                ja: "本編のエラー通知を止める");

            loc.Register(BlockVanillaErrorPopupDesc,
                "Don't show the game's own \"errors in the previous run\" popup on the title screen.\n"
                + "The game's log files are still written; save-data and sound-driver errors still pop up.",
                zh: "进标题画面时不再弹原版的\"上次运行出过错误\"告知框。\n"
                    + "原版日志照常写；读存档出错、声音驱动出错的告知照常弹。",
                zhTc: "進入標題畫面時不再跳出原版的「上次執行時發生錯誤」通知視窗。\n"
                    + "原版日誌照常寫入；讀取存檔出錯、音效驅動程式出錯的通知仍會照常跳出。",
                ja: "タイトル画面で本編の「前回のプレイでエラーが発生しました」通知を表示しません。\n"
                    + "本編のログは通常どおり書き出されます。セーブデータやサウンドドライバのエラー通知は表示されます。");

            loc.Register(ResStrictMode, "Strict resource mode",
                zh: "资源严格模式",
                zhTc: "資源嚴格模式",
                ja: "リソース厳格モード");

            loc.Register(ResStrictModeDesc,
                "Throw an exception when a mod asset is missing, instead of logging an error and "
                + "using a placeholder.\nFor mod authors — leave it off while playing.",
                zh: "找不到模组素材时抛异常，而不是记录错误并用占位对象顶替。\n"
                    + "这是给模组作者用的，平时玩请保持关闭。",
                zhTc: "找不到模組素材時擲回例外，而不是記錄錯誤並以預留位置物件替代。\n"
                    + "這是給模組作者用的，平時遊玩請保持關閉。",
                ja: "MODの素材が見つからないとき、エラー記録と代替表示ではなく例外を投げます。\n"
                    + "MOD制作者向けです。通常プレイではオフのままに。");

            loc.Register(DevConsole, "Mod console",
                zh: "模组控制台",
                zhTc: "模組控制台",
                ja: "MODコンソール");

            loc.Register(DevConsoleDesc,
                "Press the console key to open a command console for testing mods: give items, equip plugins, "
                + "read and change values, run command files. Type help in it for the list.\nFor mod authors; "
                + "game input pauses while it's open.",
                zh: "按控制台键呼出命令控制台，用来测试模组：给物品、装插件、读写数值、执行命令文件等。在里面输入 help 查看全部命令。\n"
                    + "这是给模组作者用的；控制台开着时游戏不接收按键。",
                zhTc: "按下控制台鍵呼出命令控制台，用來測試模組：給予物品、裝備插件、讀寫數值、執行命令檔等。在裡面輸入 help 查看全部命令。\n"
                    + "這是給模組作者用的；控制台開啟時遊戲不接收按鍵。",
                ja: "コンソールキーでMODテスト用のコマンドコンソールを開きます（アイテム付与、プラグイン装備、値の読み書き、コマンドファイルの実行など）。"
                    + "中で help と入力するとコマンド一覧が出ます。\nMOD制作者向けです。開いている間ゲームはキー入力を受け付けません。");

            loc.Register(DevConsoleKey, "Console key",
                zh: "控制台键",
                zhTc: "控制台鍵",
                ja: "コンソールキー");

            loc.Register(DevConsoleKeyDesc, "The key that opens and closes the mod console. Esc also closes it.",
                zh: "打开和关闭模组控制台的键。Esc 也能关闭。",
                zhTc: "開啟和關閉模組控制台的鍵。Esc 也能關閉。",
                ja: "MODコンソールを開閉するキーです。Esc でも閉じられます。");

            loc.Register(DevConsoleLog, "Log in console",
                zh: "控制台显示日志",
                zhTc: "控制台顯示日誌",
                ja: "コンソールにログを表示");

            loc.Register(DevConsoleLogDesc, "Which messages from BepInEx/LogOutput.log also show up in the mod console.",
                zh: "BepInEx/LogOutput.log 里哪些消息也显示在模组控制台里。",
                zhTc: "BepInEx/LogOutput.log 裡哪些訊息也顯示在模組控制台中。",
                ja: "BepInEx/LogOutput.log のどのメッセージをMODコンソールにも表示するか。");

            loc.Register(DevConsoleLogOff, "None", zh: "不显示", zhTc: "不顯示", ja: "表示しない");
            loc.Register(DevConsoleLogErrors, "Errors", zh: "错误", zhTc: "錯誤", ja: "エラー");
            loc.Register(DevConsoleLogWarnings, "Warnings and errors", zh: "警告和错误", zhTc: "警告和錯誤", ja: "警告とエラー");
            loc.Register(DevConsoleLogAll, "Everything", zh: "全部", zhTc: "全部", ja: "すべて");

            loc.Register(ResFrameBudget, "Resource loading budget per frame (ms)",
                zh: "每帧资源加载预算（毫秒）",
                zhTc: "每幀資源載入預算（毫秒）",
                ja: "1フレームあたりのリソース読み込み時間（ミリ秒）");

            loc.Register(ResFrameBudgetDesc,
                "Time spent each frame on loading mod assets in the background (textures, PXLS, …); the rest "
                + "continues next frame.\nHigher loads mod assets sooner but makes the frame "
                + "rate less even.",
                zh: "每帧用在后台加载模组素材（纹理、PXLS 等）上的时间，没做完的留到下一帧。\n"
                    + "调大加载更快，但帧率没那么平稳。",
                zhTc: "每幀用於背景載入模組素材（材質、PXLS 等）的時間，沒做完的留到下一幀。\n"
                    + "調高會載入得更快，但幀率較不穩定。",
                ja: "MODの素材（テクスチャやPXLSなど）の読み込みに1フレームで使う時間です。残りは次のフレームへ。\n"
                    + "大きくすると読み込みは早くなりますが、フレームレートは不安定になります。");
        }
    }
}
