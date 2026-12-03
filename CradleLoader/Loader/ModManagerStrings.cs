using CradleLoader.Localization;

namespace CradleLoader.Loader
{
    /// <summary>
    /// 模组管理页（<see cref="CLManagementUI"/>、<see cref="CLModDetailPopup"/>、<see cref="CLRestartPrompt"/>）全部界面文案的内置翻译。写法见 <see cref="BuiltinTexts"/>。
    /// 走内置表而非 <c>.clang</c>，确保玩家在此关闭出问题的模组时该页文案不会被那个模组顶掉。
    /// </summary>
    internal static class ModManagerStrings
    {
        // ---- 页面骨架 ----
        internal const string Title = "&&cl_manager_title";
        internal const string SectionMods = "&&cl_manager_section_mods";
        internal const string Empty = "&&cl_manager_empty";
        internal const string RowFailed = "&&cl_manager_row_failed";
        internal const string RowProblem = "&&cl_manager_row_problem";

        /// <summary>列表底部那行"有 N 项没应用"的提醒，<c>{0}</c> 是条数。</summary>
        internal const string PendingNote = "&&cl_manager_pending_note";

        // ---- 底部确定/取消按钮条 ----
        internal const string CmdSubmit = "&&cl_manager_cmd_submit";
        internal const string CmdCancel = "&&cl_manager_cmd_cancel";
        internal const string CmdBack = "&&cl_manager_cmd_back";

        // ---- 重启确认窗 ----
        /// <summary>确认窗正文，<c>{0}</c> 是待应用的条数。</summary>
        internal const string PromptMessage = "&&cl_manager_prompt_message";
        internal const string PromptConfirm = "&&cl_manager_prompt_confirm";
        internal const string PromptCancel = "&&cl_manager_prompt_cancel";

        // ---- 右侧详情浮窗 ----
        internal const string DetailAuthor = "&&cl_manager_detail_author";
        internal const string DetailDescription = "&&cl_manager_detail_description";
        internal const string DetailUrl = "&&cl_manager_detail_url";
        internal const string DetailPendingDisable = "&&cl_manager_detail_pending_disable";
        internal const string DetailPendingEnable = "&&cl_manager_detail_pending_enable";
        internal const string DetailDisabled = "&&cl_manager_detail_disabled";
        internal const string DetailProblem = "&&cl_manager_detail_problem";
        internal const string DetailFailed = "&&cl_manager_detail_failed";

        /// <summary>登记本表文案，由 <see cref="BuiltinTexts.RegisterAll"/> 调用。</summary>
        internal static void Register(LocalizationAPI loc)
        {
            loc.Register(Title, "CradleLoader Mod Manager",
                zh: "摇篮模组 · 模组管理",
                zhTc: "搖籃模組 · 模組管理",
                ja: "CradleLoader MOD管理");

            loc.Register(SectionMods, "Mod list",
                zh: "模组列表",
                zhTc: "模組列表",
                ja: "MOD一覧");

            loc.Register(Empty, "(none found)",
                zh: "（未检测到）",
                zhTc: "（未偵測到）",
                ja: "（検出されませんでした）");

            // 前导两个空格是排版所需，翻译时请保留。
            loc.Register(RowFailed, "  (failed)",
                zh: "  (操作失败)",
                zhTc: "  (操作失敗)",
                ja: "  (失敗)");

            loc.Register(RowProblem, "  (not loaded)",
                zh: "  (未加载)",
                zhTc: "  (未載入)",
                ja: "  (未読み込み)");

            // 不自动换行、高度固定，各语言译文都须压在一行内（面板宽约 460px）。
            loc.Register(PendingNote,
                "*  {0} change(s) pending — OK applies them on restart, Cancel discards them.",
                zh: "*  有 {0} 项修改尚未应用（确定后重启生效，取消则全部放弃）",
                zhTc: "*  有 {0} 項變更尚未套用（確定後重啟生效，取消則全部捨棄）",
                ja: "*  未適用の変更が {0} 件（決定で再起動して反映、キャンセルで破棄）");

            loc.Register(CmdSubmit, "OK",
                zh: "确定",
                zhTc: "確定",
                ja: "決定");

            loc.Register(CmdCancel, "Cancel",
                zh: "取消",
                zhTc: "取消",
                ja: "キャンセル");

            loc.Register(CmdBack, "Back",
                zh: "返回",
                zhTc: "返回",
                ja: "戻る");

            // 窗口高度 CLRestartPrompt.PromptH 按此处最长译文定的，大幅加长需同步调整。
            loc.Register(PromptMessage,
                "{0} mod enable/disable change(s) are not applied yet.\n"
                + "They take effect on the next launch — they cannot be applied while the game is running.\n\n"
                + "OK: save them and quit the game, then start it again yourself.\n"
                + "Cancel: go back to the list, keeping the changes.",
                zh: "有 {0} 项模组启停修改尚未应用。\n"
                    + "这类修改要等下次启动游戏才会生效，本次游戏内无法热更。\n\n"
                    + "确定：保存修改并关闭游戏，之后请手动重新启动。\n"
                    + "取消：返回列表，修改仍然保留。",
                zhTc: "有 {0} 項模組啟用／停用的變更尚未套用。\n"
                    + "這類變更要等下次啟動遊戲才會生效，無法在遊戲執行中即時套用。\n\n"
                    + "確定：儲存變更並關閉遊戲，之後請手動重新啟動。\n"
                    + "取消：返回列表，變更仍會保留。",
                ja: "MODの有効/無効の変更が {0} 件、まだ適用されていません。\n"
                    + "この種の変更は、次回起動時に反映されます。"
                    + "ゲーム中に反映することはできません。\n\n"
                    + "決定：変更を保存してゲームを終了します。そのあと手動で起動し直してください。\n"
                    + "キャンセル：一覧に戻ります。変更はそのまま保持されます。");

            loc.Register(PromptConfirm, "OK (quit game)",
                zh: "确定（关闭游戏）",
                zhTc: "確定（關閉遊戲）",
                ja: "決定（ゲームを終了）");

            loc.Register(PromptCancel, "Cancel (back to list)",
                zh: "取消（返回列表）",
                zhTc: "取消（返回列表）",
                ja: "キャンセル（一覧に戻る）");

            loc.Register(DetailAuthor, "Author: ",
                zh: "作者：",
                zhTc: "作者：",
                ja: "作者：");

            loc.Register(DetailDescription, "About: ",
                zh: "简介：",
                zhTc: "簡介：",
                ja: "概要：");

            loc.Register(DetailUrl, "Link: ",
                zh: "链接：",
                zhTc: "連結：",
                ja: "リンク：");

            loc.Register(DetailPendingDisable, "Enabled now, will be disabled after restart",
                zh: "当前已启用，待禁用（确定后重启生效）",
                zhTc: "目前已啟用，待停用（確定後重啟生效）",
                ja: "現在は有効、無効化予定（決定後に反映）");

            loc.Register(DetailPendingEnable, "Disabled now, will be enabled after restart",
                zh: "当前已禁用，待启用（确定后重启生效）",
                zhTc: "目前已停用，待啟用（確定後重啟生效）",
                ja: "現在は無効、有効化予定（決定後に反映）");

            loc.Register(DetailDisabled, "Disabled",
                zh: "已禁用",
                zhTc: "已停用",
                ja: "無効");

            loc.Register(DetailProblem, "Not loaded: ",
                zh: "未加载：",
                zhTc: "未載入：",
                ja: "未読み込み：");

            loc.Register(DetailFailed, "Failed: ",
                zh: "操作失败：",
                zhTc: "操作失敗：",
                ja: "失敗：");
        }
    }
}
