using CradleLoader.Localization;
using CradleLoader.UI;

namespace CradleLoader.Title
{
    /// <summary>
    /// 标题画面告知页的文案，登记进 CradleLoader 的内置文案表；告知页只查内置表（见 <see cref="TitleNotice"/>），
    /// 本地化机制自身出问题时也能显示。由 <c>Plugin.Awake</c> 登记。
    /// </summary>
    internal static class NoticeStrings
    {
        const string P = "cl.notice.";

        internal const string SeeLog = P + "see_log";

        internal const string ErrorHeading = P + "error.heading";
        internal const string ErrorSummary = P + "error.summary";
        internal const string ErrorMore = P + "error.more";
        internal const string ErrorUnknownSource = P + "error.unknown_source";
        internal const string ErrorConfirm = P + "error.confirm";
        internal const string ErrorHint = P + "error.hint";

        internal const string FatalHeading = P + "fatal.heading";
        internal const string FatalSource = P + "fatal.source";
        internal const string FatalMoreDetails = P + "fatal.more_details";
        internal const string FatalOthers = P + "fatal.others";
        internal const string FatalDefaultAction = P + "fatal.default_action";
        internal const string FatalQuit = P + "fatal.quit";
        internal const string FatalHint = P + "fatal.hint";

        internal const string WarningHeading = P + "warning.heading";
        internal const string WarningBody = P + "warning.body";
        internal const string WarningDisclaimer = P + "warning.disclaimer";
        internal const string WarningGuidelines = P + "warning.guidelines";
        internal const string WarningConfirm = P + "warning.confirm";
        internal const string WarningSelfLabel = P + "warning.self_label";
        internal const string WarningHint = P + "warning.hint";

        internal static void Register()
        {
            LocalizationAPI loc = CLAPI.Localization;

            loc.Register(SeeLog, new LocalizedText("Details: BepInEx/LogOutput.log")
            {
                ["zh"] = "详情见 BepInEx/LogOutput.log",
                ["ja"] = "詳細は BepInEx/LogOutput.log を参照してください",
            });

            // ---------- 本次运行出现的错误 ----------
            loc.Register(ErrorHeading, new LocalizedText("Errors This Run")
            {
                ["zh"] = "本次运行出现的错误",
                ["ja"] = "今回の実行で発生したエラー",
            });
            loc.Register(ErrorSummary, new LocalizedText("{0} kind(s) of error were recorded:")
            {
                ["zh"] = "记录到 {0} 类错误：",
                ["ja"] = "{0} 種類のエラーが記録されました：",
            });
            loc.Register(ErrorMore, new LocalizedText("...and {0} more")
            {
                ["zh"] = "……另有 {0} 类",
                ["ja"] = "……ほか {0} 種類",
            });
            loc.Register(ErrorUnknownSource, new LocalizedText("unknown source")
            {
                ["zh"] = "来源不明",
                ["ja"] = "発生元不明",
            });
            loc.Register(ErrorConfirm, new LocalizedText("GOT IT")
            {
                ["zh"] = "我知道了",
                ["ja"] = "了解しました",
            });
            loc.Register(ErrorHint, new LocalizedText($"{KeyHint.Submit} confirm")
            {
                ["zh"] = $"{KeyHint.Submit} 确认",
                ["ja"] = $"{KeyHint.Submit} 決定",
            });

            // ---------- 致命错误 ----------
            loc.Register(FatalHeading, new LocalizedText("CANNOT CONTINUE: BROKEN MOD SETUP")
            {
                ["zh"] = "无法继续：模组环境有问题",
                ["ja"] = "続行不可：MOD環境に問題があります",
            });
            loc.Register(FatalSource, new LocalizedText("reported by {0}")
            {
                ["zh"] = "由 {0} 判定",
                ["ja"] = "{0} による判定",
            });
            loc.Register(FatalMoreDetails, new LocalizedText("...and {0} more, see the log")
            {
                ["zh"] = "……另有 {0} 条明细，见日志",
                ["ja"] = "……ほか {0} 件、詳細はログを参照",
            });
            loc.Register(FatalOthers, new LocalizedText("{0} more fatal error(s) were reported this run, see the log")
            {
                ["zh"] = "本局还报出了另外 {0} 条致命错误，同样见日志",
                ["ja"] = "今回はさらに {0} 件の致命的エラーが報告されました（ログ参照）",
            });
            loc.Register(FatalDefaultAction, new LocalizedText("Turn off the mods involved (see above and the log), then start the game again.")
            {
                ["zh"] = "请关掉涉及的模组（见上方与日志），然后重新启动游戏。",
                ["ja"] = "関係するMOD（上記およびログ参照）を無効化してから、ゲームを再起動してください。",
            });
            loc.Register(FatalQuit, new LocalizedText("QUIT GAME")
            {
                ["zh"] = "退出游戏",
                ["ja"] = "ゲームを終了する",
            });
            loc.Register(FatalHint, new LocalizedText($"{KeyHint.Submit} quit")
            {
                ["zh"] = $"{KeyHint.Submit} 退出",
                ["ja"] = $"{KeyHint.Submit} 終了",
            });

            // ---------- 模组环境提示（正文里的 {0} 是问题反馈地址） ----------
            loc.Register(WarningHeading, new LocalizedText("MODDED GAME NOTICE")
            {
                ["zh"] = "模组环境提示",
                ["ja"] = "MOD環境について",
            });
            loc.Register(WarningBody, new LocalizedText(
                "This copy is modded, so it no longer behaves like the original. A crash, a freeze, a broken save or anything else odd is not automatically a bug in the base game.\n"
                + "Check it yourself first: turn the suspect mods off from the CradleLoader page and restart; if it still happens with every mod disabled, confirm it once on a clean, unmodded copy. Until then, do not report it to the game's original author or the official channels. Report confirmed mod issues to that mod's author.\n"
                + "If CradleLoader itself reports an error, please submit BepInEx/LogOutput.log to {0}.")
            {
                ["zh"] = "你的游戏装了模组，运行结果和原版并不一致。崩溃、卡死、存档损坏或任何奇怪的表现，都不能默认是游戏本体的问题。\n"
                         + "请先自己排查：在标题画面的摇篮模组页里关掉可疑的模组，重启看问题是否还在；全部模组都关掉后仍然复现，再用一份干净的游戏本体确认一次。在这之前请不要把问题反馈给游戏原作者或官方渠道；确认是某个模组导致的，请反馈给该模组的作者。\n"
                         + "如果摇篮模组自己报了错，请把 BepInEx/LogOutput.log 提交到 {0}。",
                ["ja"] = "このゲームにはMODが導入されており、挙動はオリジナルと同じではありません。クラッシュ・フリーズ・セーブデータの破損など、おかしな症状がゲーム本体の不具合とは限りません。\n"
                         + "まずご自身で切り分けてください：タイトル画面の CradleLoader ページで疑わしいMODを無効化して再起動し、すべてのMODを無効にしても再現する場合は、MODを一切入れていない状態でもう一度確認してください。それまではゲームの原作者や公式の窓口へ報告しないでください。MODが原因と判明した場合は、そのMODの作者へご報告ください。\n"
                         + "CradleLoader 自体がエラーを報告した場合は、BepInEx/LogOutput.log を {0} へご提出ください。",
            });
            loc.Register(WarningDisclaimer, new LocalizedText(
                "CradleLoader is a non-commercial, community-created framework. It is not an official product, and it carries no affiliation with, endorsement by, or support from NanameHacha. It is published with the game author's permission, on the condition that it follows the official mod-creation guidelines; that permission is not an endorsement. Mods built on CradleLoader are the sole responsibility of their own authors.\n"
                + "CradleLoader has no plans, now or in the future, to be made compatible with any other mod framework. Forcing such compatibility is done entirely at your own risk.")
            {
                ["zh"] = "摇篮模组（CradleLoader）是非商业的社区自制框架，并非官方产品，与 NanameHacha 没有任何隶属关系，也未获得其背书或技术支持。本框架是在遵守官方模组创作规则的前提下、经游戏作者许可公开发布的；许可不等于官方认可。使用 CradleLoader 制作的模组，责任完全由各自的模组作者承担。\n"
                         + "摇篮模组不提供与其他模组框架的兼容层。如果强行使其兼容，后果自负。",
                ["ja"] = "CradleLoader は非営利のコミュニティ制作フレームワークであり、公式の製品ではありません。NanameHacha とは一切関係がなく、公認およびサポートも受けていません。公式のMOD作成規約を遵守することを条件に、ゲーム作者の許可を得て公開されています（許可は公認を意味するものではありません）。CradleLoader を用いて制作されたMODの責任は、それぞれのMOD作者にあります。\n"
                         + "CradleLoader は今後、他のMODフレームワークとの互換性を持たせる予定は一切ありません。無理に互換させた場合の結果はすべて自己責任となります。",
            });
            loc.Register(WarningGuidelines, new LocalizedText("OPEN THE GUIDELINES PAGE")
            {
                ["zh"] = "打开官方规则页",
                ["ja"] = "規約ページを開く",
            });
            loc.Register(WarningConfirm, new LocalizedText("I UNDERSTAND")
            {
                ["zh"] = "我已了解",
                ["ja"] = "了解しました",
            });

            // 语言切换按钮上显示的语言名，照惯例用它自己的语言写。
            loc.Register(WarningSelfLabel, new LocalizedText("English")
            {
                ["zh"] = "中文",
                ["ja"] = "日本語",
            });
            loc.Register(WarningHint, new LocalizedText($"{KeyHint.Left}{KeyHint.Right} language    {KeyHint.Submit} confirm")
            {
                ["zh"] = $"{KeyHint.Left}{KeyHint.Right} 切换语言    {KeyHint.Submit} 确认",
                ["ja"] = $"{KeyHint.Left}{KeyHint.Right} 言語切替    {KeyHint.Submit} 決定",
            });
        }
    }
}
