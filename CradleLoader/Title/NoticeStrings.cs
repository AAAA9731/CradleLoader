using CradleLoader.Localization;
using CradleLoader.UI;

namespace CradleLoader.Title
{
    /// <summary>
    /// 标题画面告知页的内置文案。写法见 <see cref="BuiltinTexts"/>；告知页只查文案表（见 <see cref="TitleNotice"/>），
    /// 本地化机制自身出问题时也能显示，模组环境提示页还能按页内选的语言取文案。
    /// </summary>
    internal static class NoticeStrings
    {
        internal const string SeeLog = "&&cl_notice_see_log";

        internal const string ErrorHeading = "&&cl_notice_error_heading";
        internal const string ErrorSummary = "&&cl_notice_error_summary";
        internal const string ErrorMore = "&&cl_notice_error_more";
        internal const string ErrorConfirm = "&&cl_notice_error_confirm";
        internal const string ErrorHint = "&&cl_notice_error_hint";

        internal const string ModLoadHeading = "&&cl_notice_modload_heading";
        internal const string ModLoadLine = "&&cl_notice_modload_line";
        internal const string ModLoadMore = "&&cl_notice_modload_more";
        internal const string ModLoadDetails = "&&cl_notice_modload_details";
        internal const string ModLoadManifest = "&&cl_notice_modload_manifest";
        internal const string ModLoadIdConflict = "&&cl_notice_modload_id_conflict";
        internal const string ModLoadCycle = "&&cl_notice_modload_cycle";
        internal const string ModLoadInstall = "&&cl_notice_modload_install";
        internal const string ModLoadMissingDependency = "&&cl_notice_modload_missing_dependency";
        internal const string ModLoadDependencyVersion = "&&cl_notice_modload_dependency_version";
        internal const string ModLoadDependencyNotLoaded = "&&cl_notice_modload_dependency_not_loaded";
        internal const string ModLoadOther = "&&cl_notice_modload_other";

        internal const string FatalHeading = "&&cl_notice_fatal_heading";
        internal const string FatalSource = "&&cl_notice_fatal_source";
        internal const string FatalMoreDetails = "&&cl_notice_fatal_more_details";
        internal const string FatalOthers = "&&cl_notice_fatal_others";
        internal const string FatalDefaultAction = "&&cl_notice_fatal_default_action";
        internal const string FatalQuit = "&&cl_notice_fatal_quit";
        internal const string FatalHint = "&&cl_notice_fatal_hint";

        internal const string WarningHeading = "&&cl_notice_warning_heading";
        internal const string WarningBody = "&&cl_notice_warning_body";
        internal const string WarningDisclaimer = "&&cl_notice_warning_disclaimer";
        internal const string WarningGuidelines = "&&cl_notice_warning_guidelines";
        internal const string WarningConfirm = "&&cl_notice_warning_confirm";
        internal const string WarningSelfLabel = "&&cl_notice_warning_self_label";
        internal const string WarningHint = "&&cl_notice_warning_hint";

        /// <summary>登记本表文案，由 <see cref="BuiltinTexts.RegisterAll"/> 调用。</summary>
        internal static void Register(LocalizationAPI loc)
        {
            loc.Register(SeeLog, "Details: BepInEx/LogOutput.log",
                zh: "详情见 BepInEx/LogOutput.log",
                zhTc: "詳細內容請見 BepInEx/LogOutput.log",
                ja: "詳細は BepInEx/LogOutput.log を参照してください");

            // ---------- 本次运行出现的错误 ----------
            loc.Register(ErrorHeading, "Errors This Run",
                zh: "本次运行出现的错误",
                zhTc: "本次執行發生的錯誤",
                ja: "今回の実行で発生したエラー");
            loc.Register(ErrorSummary, "{0} kind(s) of error were recorded:",
                zh: "记录到 {0} 类错误：",
                zhTc: "記錄到 {0} 類錯誤：",
                ja: "{0} 種類のエラーが記録されました：");
            loc.Register(ErrorMore, "...and {0} more",
                zh: "……另有 {0} 类",
                zhTc: "……另有 {0} 類",
                ja: "……ほか {0} 種類");
            loc.Register(ErrorConfirm, "GOT IT",
                zh: "我知道了",
                zhTc: "我知道了",
                ja: "了解しました");
            loc.Register(ErrorHint, $"{KeyHint.Submit} confirm",
                zh: $"{KeyHint.Submit} 确认",
                zhTc: $"{KeyHint.Submit} 確認",
                ja: $"{KeyHint.Submit} 決定");

            // ---------- 模组加载失败（每行 {0} 是模组名，{1} 是原因；原因里的 {0} 是涉及的另一个模组或插件） ----------
            loc.Register(ModLoadHeading, "These Mods Failed to Load",
                zh: "以下模组加载失败",
                zhTc: "以下模組載入失敗",
                ja: "以下のMODを読み込めませんでした");
            loc.Register(ModLoadLine, "{0}: {1}",
                zh: "{0}：{1}",
                zhTc: "{0}：{1}",
                ja: "{0}：{1}");
            loc.Register(ModLoadMore, "...and {0} more",
                zh: "……另有 {0} 个",
                zhTc: "……另有 {0} 個",
                ja: "……ほか {0} 件");
            loc.Register(ModLoadDetails, "The other mods run as usual. Details: BepInEx/LogOutput.log. These mods can be disabled on the CradleLoader page.",
                zh: "其余模组照常运行。详情见 BepInEx/LogOutput.log；可以在摇篮模组页里禁用这些模组。",
                zhTc: "其餘模組照常運作。詳細內容請見 BepInEx/LogOutput.log；可以在搖籃模組頁面停用這些模組。",
                ja: "ほかのMODは通常どおり動作します。詳細は BepInEx/LogOutput.log を参照してください。これらのMODは CradleLoader ページで無効化できます。");
            loc.Register(ModLoadManifest, "About.xml is invalid",
                zh: "清单有误",
                zhTc: "About.xml 有誤",
                ja: "About.xml に誤りがあります");
            loc.Register(ModLoadIdConflict, "its Id is already used by the plugin {0}",
                zh: "Id 与已安装的插件 {0} 重复",
                zhTc: "Id 與已安裝的外掛 {0} 重複",
                ja: "Id が導入済みのプラグイン {0} と重複しています");
            loc.Register(ModLoadCycle, "cannot be loaded (circular dependency)",
                zh: "无法加载（循环依赖）",
                zhTc: "無法載入（循環相依）",
                ja: "読み込めません（循環依存）");
            loc.Register(ModLoadInstall, "error while unpacking it or generating its plugin",
                zh: "解包或生成出错",
                zhTc: "解壓縮或產生外掛時出錯",
                ja: "展開またはプラグインの生成中にエラーが発生しました");
            loc.Register(ModLoadMissingDependency, "missing dependency {0}",
                zh: "缺少依赖 {0}",
                zhTc: "缺少相依項目 {0}",
                ja: "依存先 {0} がありません");
            loc.Register(ModLoadDependencyVersion, "the installed version of {0} is not the one required",
                zh: "依赖 {0} 的版本不符",
                zhTc: "相依項目 {0} 的版本不符",
                ja: "依存先 {0} のバージョンが要件を満たしていません");
            loc.Register(ModLoadDependencyNotLoaded, "dependency {0} was not loaded",
                zh: "依赖 {0} 没有加载",
                zhTc: "相依項目 {0} 未載入",
                ja: "依存先 {0} が読み込まれていません");
            loc.Register(ModLoadOther, "not loaded by BepInEx",
                zh: "没有被 BepInEx 加载",
                zhTc: "未被 BepInEx 載入",
                ja: "BepInEx に読み込まれませんでした");

            // ---------- 致命错误 ----------
            loc.Register(FatalHeading, "CANNOT CONTINUE: BROKEN MOD SETUP",
                zh: "无法继续：模组环境有问题",
                zhTc: "無法繼續：模組環境有問題",
                ja: "続行不可：MOD環境に問題があります");
            loc.Register(FatalSource, "reported by {0}",
                zh: "由 {0} 判定",
                zhTc: "由 {0} 判定",
                ja: "{0} による判定");
            loc.Register(FatalMoreDetails, "...and {0} more, see the log",
                zh: "……另有 {0} 条明细，见日志",
                zhTc: "……另有 {0} 條明細，請見日誌",
                ja: "……ほか {0} 件、詳細はログを参照");
            loc.Register(FatalOthers, "{0} more fatal error(s) were reported this run, see the log",
                zh: "本局还报出了另外 {0} 条致命错误，同样见日志",
                zhTc: "本次執行還回報了另外 {0} 條致命錯誤，同樣請見日誌",
                ja: "今回はさらに {0} 件の致命的エラーが報告されました（ログ参照）");
            loc.Register(FatalDefaultAction, "Turn off the mods involved (see above and the log), then start the game again.",
                zh: "请关掉涉及的模组（见上方与日志），然后重新启动游戏。",
                zhTc: "請關閉相關的模組（見上方與日誌），然後重新啟動遊戲。",
                ja: "関係するMOD（上記およびログ参照）を無効化してから、ゲームを再起動してください。");
            loc.Register(FatalQuit, "QUIT GAME",
                zh: "退出游戏",
                zhTc: "結束遊戲",
                ja: "ゲームを終了する");
            loc.Register(FatalHint, $"{KeyHint.Submit} quit",
                zh: $"{KeyHint.Submit} 退出",
                zhTc: $"{KeyHint.Submit} 結束",
                ja: $"{KeyHint.Submit} 終了");

            // ---------- 模组环境提示（正文里的 {0} 是问题反馈地址） ----------
            loc.Register(WarningHeading, "MODDED GAME NOTICE",
                zh: "模组环境提示",
                zhTc: "模組環境提示",
                ja: "MOD環境について");
            loc.Register(WarningBody,
                "This copy is modded, so it no longer behaves like the original. A crash, a freeze, a broken save or anything else odd is not automatically a bug in the base game.\n"
                + "Check it yourself first: turn the suspect mods off from the CradleLoader page and restart; if it still happens with every mod disabled, confirm it once on a clean, unmodded copy. Until then, do not report it to the game's original author or the official channels. Report confirmed mod issues to that mod's author.\n"
                + "If CradleLoader itself reports an error, please submit BepInEx/LogOutput.log to {0}.",
                zh: "你的游戏装了模组，运行结果和原版并不一致。崩溃、卡死、存档损坏或任何奇怪的表现，都不能默认是游戏本体的问题。\n"
                    + "请先自己排查：在标题画面的摇篮模组页里关掉可疑的模组，重启看问题是否还在；全部模组都关掉后仍然复现，再用一份干净的游戏本体确认一次。在这之前请不要把问题反馈给游戏原作者或官方渠道；确认是某个模组导致的，请反馈给该模组的作者。\n"
                    + "如果摇篮模组自己报了错，请把 BepInEx/LogOutput.log 提交到 {0}。",
                zhTc: "你的遊戲安裝了模組，執行結果與原版並不一致。當機、卡死、存檔損毀或任何奇怪的狀況，都不能預設是遊戲本體的問題。\n"
                    + "請先自行排查：在標題畫面的搖籃模組頁面關閉可疑的模組，重新啟動看看問題是否仍在；關閉所有模組後仍會發生，再用一份乾淨的遊戲本體確認一次。在此之前請不要將問題回報給遊戲原作者或官方管道；確認是某個模組造成的，請回報給該模組的作者。\n"
                    + "如果是搖籃模組本身回報了錯誤，請將 BepInEx/LogOutput.log 提交至 {0}。",
                ja: "このゲームにはMODが導入されており、挙動はオリジナルと同じではありません。クラッシュ・フリーズ・セーブデータの破損など、おかしな症状がゲーム本体の不具合とは限りません。\n"
                    + "まずご自身で切り分けてください：タイトル画面の CradleLoader ページで疑わしいMODを無効化して再起動し、すべてのMODを無効にしても再現する場合は、MODを一切入れていない状態でもう一度確認してください。それまではゲームの原作者や公式の窓口へ報告しないでください。MODが原因と判明した場合は、そのMODの作者へご報告ください。\n"
                    + "CradleLoader 自体がエラーを報告した場合は、BepInEx/LogOutput.log を {0} へご提出ください。");
            loc.Register(WarningDisclaimer,
                "CradleLoader is a non-commercial, community-created framework. It is not an official product, and it carries no affiliation with, endorsement by, or support from NanameHacha. It is published with the game author's permission, on the condition that it follows the official mod-creation guidelines; that permission is not an endorsement. Mods built on CradleLoader are the sole responsibility of their own authors.\n"
                + "CradleLoader has no plans, now or in the future, to be made compatible with any other mod framework. Forcing such compatibility is done entirely at your own risk.",
                zh: "摇篮模组（CradleLoader）是非商业的社区自制框架，并非官方产品，与 NanameHacha 没有任何隶属关系，也未获得其背书或技术支持。本框架是在遵守官方模组创作规则的前提下、经游戏作者许可公开发布的；许可不等于官方认可。使用 CradleLoader 制作的模组，责任完全由各自的模组作者承担。\n"
                    + "摇篮模组不提供与其他模组框架的兼容层。如果强行使其兼容，后果自负。",
                zhTc: "搖籃模組（CradleLoader）是非商業的社群自製框架，並非官方產品，與 NanameHacha 沒有任何隸屬關係，也未獲得其背書或技術支援。本框架是在遵守官方模組創作規範的前提下、經遊戲作者許可公開發布的；許可不等於官方認可。使用 CradleLoader 製作的模組，責任完全由各自的模組作者承擔。\n"
                    + "搖籃模組不提供與其他模組框架的相容層。如果強行使其相容，後果自負。",
                ja: "CradleLoader は非営利のコミュニティ制作フレームワークであり、公式の製品ではありません。NanameHacha とは一切関係がなく、公認およびサポートも受けていません。公式のMOD作成規約を遵守することを条件に、ゲーム作者の許可を得て公開されています（許可は公認を意味するものではありません）。CradleLoader を用いて制作されたMODの責任は、それぞれのMOD作者にあります。\n"
                    + "CradleLoader は今後、他のMODフレームワークとの互換性を持たせる予定は一切ありません。無理に互換させた場合の結果はすべて自己責任となります。");
            loc.Register(WarningGuidelines, "OPEN THE GUIDELINES PAGE",
                zh: "打开官方规则页",
                zhTc: "開啟官方規範頁面",
                ja: "規約ページを開く");
            loc.Register(WarningConfirm, "I UNDERSTAND",
                zh: "我已了解",
                zhTc: "我已了解",
                ja: "了解しました");

            // 语言切换按钮上显示的语言名，照惯例用它自己的语言写。
            loc.Register(WarningSelfLabel, "English",
                zh: "简体中文",
                zhTc: "繁體中文",
                ja: "日本語");
            loc.Register(WarningHint, $"{KeyHint.Left}{KeyHint.Right} language    {KeyHint.Submit} confirm",
                zh: $"{KeyHint.Left}{KeyHint.Right} 切换语言    {KeyHint.Submit} 确认",
                zhTc: $"{KeyHint.Left}{KeyHint.Right} 切換語言    {KeyHint.Submit} 確認",
                ja: $"{KeyHint.Left}{KeyHint.Right} 言語切替    {KeyHint.Submit} 決定");
        }
    }
}
