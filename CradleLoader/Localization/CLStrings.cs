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
        internal const string DefaultCategory = "&" + P + "category";
        internal const string DefaultCategoryDesc = "&" + P + "category.desc";
        internal const string ResetLoader = "&" + P + "reset_loader";

        /// <summary>
        /// 产品名的本地化 key（不带 <c>&amp;</c>）。中文显示"摇篮模组"，其它语言保持 CradleLoader。
        /// 注册进 <see cref="LocalizationAPI"/> 后原版 <c>TX.Get</c> 也查得到，原版控件可直接写 <c>&amp;&amp;cl.name</c>。
        /// </summary>
        internal const string NameKey = "cl.name";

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

            // 设置界面里 CradleLoader 自带的分类页；页签宽度有限，标题要短。
            loc.Register(P + "category", new LocalizedText("Mods")
            {
                ["zh"] = "模组",
                ["ja"] = "MOD",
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

            loc.Register(P + "category.desc", new LocalizedText("Settings registered by CradleLoader and installed mods.")
            {
                ["zh"] = "摇篮模组与已安装模组注册的设置项。",
                ["ja"] = "CradleLoader と導入済みMODが登録した設定項目です。",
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

            loc.Register(P + "error_notice", new LocalizedText("Report previous run's errors")
            {
                ["zh"] = "提示上一局的错误",
                ["ja"] = "前回のエラーを通知",
            });

            loc.Register(P + "error_notice.desc", new LocalizedText(
                "If the previous run hit mod errors, crashed or froze, show a summary on the "
                + "title screen.\nReports go to BepInEx/CradleLoader/reports either way.")
            {
                ["zh"] = "上一局出现模组错误、崩溃或卡死时，在标题画面列出摘要。\n"
                       + "无论开关，报告都会写进 BepInEx/CradleLoader/reports。",
                ["ja"] = "前回の実行でMODエラー・クラッシュ・フリーズがあった場合、"
                       + "タイトル画面に概要を表示します。\n"
                       + "レポートはどちらでも BepInEx/CradleLoader/reports に出力されます。",
            });
        }
    }
}
