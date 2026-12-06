using CradleLoader.Localization;

namespace CradleLoader.Loader
{
    /// <summary>
    /// 模组管理页（<see cref="CLManagementUI"/>、<see cref="ModManagerViewModel"/>，界面是 <c>ModManager.cui</c>）全部界面文案的内置翻译。写法见 <see cref="BuiltinTexts"/>。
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

        // ---- 从 zip 安装、打开 Mods 文件夹 ----
        internal const string InstallZip = "&&cl_manager_install_zip";
        internal const string InstallZipDetail = "&&cl_manager_install_zip_detail";
        internal const string OpenMods = "&&cl_manager_open_mods";
        internal const string OpenModsDetail = "&&cl_manager_open_mods_detail";

        /// <summary>选文件对话框的标题和过滤器说明。</summary>
        internal const string DialogTitle = "&&cl_manager_dialog_title";
        internal const string DialogFilter = "&&cl_manager_dialog_filter";

        /// <summary>按钮下面那行状态（单行，不换行）：装好了几个，<c>{0}</c> 是个数。</summary>
        internal const string StatusInstalled = "&&cl_manager_status_installed";

        /// <summary>状态行：有没装上的，<c>{0}</c> 是个数。</summary>
        internal const string StatusInstallFailed = "&&cl_manager_status_install_failed";
        internal const string StatusNotWindows = "&&cl_manager_status_not_windows";

        /// <summary>状态行：选文件的窗口打不开，<c>{0}</c> 是原因。</summary>
        internal const string StatusDialogFailed = "&&cl_manager_status_dialog_failed";

        /// <summary>状态行：Mods 文件夹打不开，<c>{0}</c> 是原因。</summary>
        internal const string StatusOpenFailed = "&&cl_manager_status_open_failed";

        // ---- zip 里没装的项（ZipNoteKind 各值），{0} 是 Subject，{1} 是 Detail ----
        internal const string NoteNotAZip = "&&cl_manager_note_not_zip";
        internal const string NoteNoPackage = "&&cl_manager_note_no_package";
        internal const string NoteLoaderFiles = "&&cl_manager_note_loader_files";
        internal const string NotePluginFiles = "&&cl_manager_note_plugin_files";
        internal const string NoteOtherGameVersion = "&&cl_manager_note_other_game_version";
        internal const string NoteInvalidPackage = "&&cl_manager_note_invalid_package";
        internal const string NoteDuplicateId = "&&cl_manager_note_duplicate_id";
        internal const string NoteUnsafePath = "&&cl_manager_note_unsafe_path";
        internal const string NoteTooLarge = "&&cl_manager_note_too_large";

        // ---- 安装确认框、结果提示框 ----
        /// <summary>确认框第一行，<c>{0}</c> 是包数。</summary>
        internal const string InstallPromptTitle = "&&cl_manager_install_prompt_title";
        internal const string InstallActionNew = "&&cl_manager_install_action_new";

        /// <summary><c>{0}</c> 是旧版本号。</summary>
        internal const string InstallActionUpdate = "&&cl_manager_install_action_update";
        internal const string InstallActionReinstall = "&&cl_manager_install_action_reinstall";

        /// <summary><c>{0}</c> 是旧版本号。</summary>
        internal const string InstallActionDowngrade = "&&cl_manager_install_action_downgrade";
        internal const string InstallWarnCode = "&&cl_manager_install_warn_code";

        /// <summary><c>{0}</c> 是缺的依赖，用"、"或", "连起来。</summary>
        internal const string InstallWarnMissing = "&&cl_manager_install_warn_missing";
        /// <summary><c>{0}</c> 是依赖（<c>Id (范围)</c>），<c>{1}</c> 是已装的版本。</summary>
        internal const string InstallWarnOutdated = "&&cl_manager_install_warn_outdated";
        internal const string InstallWarnConflict = "&&cl_manager_install_warn_conflict";

        /// <summary><c>{0}</c> 是要删的旧包文件名。</summary>
        internal const string InstallWarnReplaces = "&&cl_manager_install_warn_replaces";

        /// <summary>没装的项前面的标签。</summary>
        internal const string InstallSkipped = "&&cl_manager_install_skipped";

        /// <summary>放不下时的最后一行，<c>{0}</c> 是还有几行。</summary>
        internal const string InstallMore = "&&cl_manager_install_more";

        /// <summary>警告行被截掉时，在最后一行前补的汇总（计数为 0 的不写）；<c>{0}</c> 是个数。</summary>
        internal const string InstallSummaryCode = "&&cl_manager_install_summary_code";
        internal const string InstallSummaryReplaces = "&&cl_manager_install_summary_replaces";
        internal const string InstallSummaryMissing = "&&cl_manager_install_summary_missing";
        internal const string InstallSummaryConflict = "&&cl_manager_install_summary_conflict";
        internal const string InstallPromptFooter = "&&cl_manager_install_prompt_footer";
        internal const string InstallConfirm = "&&cl_manager_install_confirm";
        internal const string InstallCancel = "&&cl_manager_install_cancel";

        /// <summary>整个 zip 一个包都装不了时提示框的第一行，<c>{0}</c> 是文件名。</summary>
        internal const string InstallNothing = "&&cl_manager_install_nothing";

        /// <summary>装完有出错时提示框的第一行。</summary>
        internal const string InstallResultErrors = "&&cl_manager_install_result_errors";

        /// <summary>提示框里没装上的包，<c>{0}</c> 是包名，<c>{1}</c> 是原因。</summary>
        internal const string InstallFailedLine = "&&cl_manager_install_failed_line";

        /// <summary>提示框里删不掉的旧包，<c>{0}</c> 是文件名，<c>{1}</c> 是原因。</summary>
        internal const string InstallNotRemovedLine = "&&cl_manager_install_not_removed_line";

        // ---- 本次从 zip 装的行、被替换的行 ----
        internal const string InstalledNew = "&&cl_manager_installed_new";

        /// <summary><c>{0}</c> 是旧版本号。</summary>
        internal const string InstalledUpdate = "&&cl_manager_installed_update";
        internal const string InstalledReinstall = "&&cl_manager_installed_reinstall";

        /// <summary><c>{0}</c> 是旧版本号。</summary>
        internal const string InstalledDowngrade = "&&cl_manager_installed_downgrade";

        /// <summary>详情里删掉的旧包，后面接文件名。</summary>
        internal const string DetailRemoved = "&&cl_manager_detail_removed";
        internal const string RowReplaced = "&&cl_manager_row_replaced";
        internal const string DetailReplaced = "&&cl_manager_detail_replaced";

        // ---- BepInEx 插件 ----
        internal const string SectionPlugins = "&&cl_manager_section_plugins";
        internal const string PluginsNote = "&&cl_manager_plugins_note";
        internal const string PluginsEmpty = "&&cl_manager_plugins_empty";
        internal const string PluginDetailGuid = "&&cl_manager_plugin_detail_guid";
        internal const string PluginDetailFile = "&&cl_manager_plugin_detail_file";
        internal const string PluginDetailLoaded = "&&cl_manager_plugin_detail_loaded";
        internal const string PluginDetailNotLoaded = "&&cl_manager_plugin_detail_not_loaded";

        /// <summary><c>{0}</c> 是依赖它的插件和模组。</summary>
        internal const string PluginDetailDependents = "&&cl_manager_plugin_detail_dependents";

        /// <summary>要禁用时的警告，<c>{0}</c> 同上。</summary>
        internal const string PluginDetailDependentsWarn = "&&cl_manager_plugin_detail_dependents_warn";

        /// <summary>重启确认框里，有从 zip 装的包时追加的一行。</summary>
        internal const string PromptInstalledNote = "&&cl_manager_prompt_installed_note";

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

            // 确认框（CuiDialog）窗口高 300、正文区 170，按此处最长译文定的，大幅加长需同步调整。
            loc.Register(PromptMessage,
                "{0} change(s) wait for a restart (mods enabled/disabled or installed, plugins enabled/disabled).\n"
                + "They cannot be applied while the game is running.\n\n"
                + "OK: save them and quit the game, then start it again yourself.\n"
                + "Cancel: go back to the list, keeping the changes.",
                zh: "有 {0} 项修改要重启后才生效（模组启停、新装的模组、BepInEx 插件启停）。\n"
                    + "本次游戏内无法热更。\n\n"
                    + "确定：保存修改并关闭游戏，之后请手动重新启动。\n"
                    + "取消：返回列表，修改仍然保留。",
                zhTc: "有 {0} 項變更要重新啟動後才生效（模組啟用／停用、新安裝的模組、BepInEx 外掛啟用／停用）。\n"
                    + "無法在遊戲執行中即時套用。\n\n"
                    + "確定：儲存變更並關閉遊戲，之後請手動重新啟動。\n"
                    + "取消：返回列表，變更仍會保留。",
                ja: "再起動後に反映される変更が {0} 件あります（MODの有効/無効・インストール、BepInEx プラグインの有効/無効）。\n"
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

            loc.Register(InstallZip, "Install from zip…",
                zh: "从 zip 安装…",
                zhTc: "從 zip 安裝…",
                ja: "zipからインストール…");

            loc.Register(InstallZipDetail, "Pick a .zip or .cmod file. The mods in it are copied into the Mods folder and take effect after a restart.",
                zh: "选一个 .zip 或 .cmod 文件，里面的模组会装进 Mods 文件夹，重启后生效。",
                zhTc: "選一個 .zip 或 .cmod 檔案，裡面的模組會裝進 Mods 資料夾，重新啟動後生效。",
                ja: ".zip または .cmod ファイルを選ぶと、中のMODを Mods フォルダーに入れます。再起動後に反映されます。");

            loc.Register(OpenMods, "Open Mods folder",
                zh: "打开 Mods 文件夹",
                zhTc: "開啟 Mods 資料夾",
                ja: "Modsフォルダーを開く");

            loc.Register(OpenModsDetail, "Open the Mods folder in Explorer. You can also put .cmod files there yourself; they take effect after a restart.",
                zh: "在资源管理器里打开 Mods 文件夹。也可以手动把 .cmod 放进去，重启后生效。",
                zhTc: "在檔案總管中開啟 Mods 資料夾。也可以手動把 .cmod 放進去，重新啟動後生效。",
                ja: "エクスプローラーで Mods フォルダーを開きます。.cmod を手動で入れてもよく、再起動後に反映されます。");

            loc.Register(DialogTitle, "Choose a mod (.zip or .cmod)",
                zh: "选择模组（.zip 或 .cmod）",
                zhTc: "選擇模組（.zip 或 .cmod）",
                ja: "MODを選択（.zip または .cmod）");

            loc.Register(DialogFilter, "Mod packages (*.zip, *.cmod)",
                zh: "模组包 (*.zip, *.cmod)",
                zhTc: "模組包 (*.zip, *.cmod)",
                ja: "MODパッケージ (*.zip, *.cmod)");

            loc.Register(StatusInstalled, "{0} mod(s) installed — restart the game to use them.",
                zh: "装好了 {0} 个模组，重启游戏后生效。",
                zhTc: "已安裝 {0} 個模組，重新啟動遊戲後生效。",
                ja: "{0} 件のMODをインストールしました。再起動後に反映されます。");

            loc.Register(StatusInstallFailed, "{0} mod(s) could not be installed.",
                zh: "有 {0} 个模组没装上。",
                zhTc: "有 {0} 個模組沒有裝上。",
                ja: "{0} 件のMODをインストールできませんでした。");

            loc.Register(StatusNotWindows, "Installing from zip needs Windows; put .cmod files into the Mods folder.",
                zh: "从 zip 安装只支持 Windows，请手动把 .cmod 放进 Mods 文件夹。",
                zhTc: "從 zip 安裝只支援 Windows，請手動把 .cmod 放進 Mods 資料夾。",
                ja: "zipからのインストールはWindowsのみ。.cmod を Mods フォルダーに入れてください。");

            loc.Register(StatusDialogFailed, "Could not open the file dialog: {0}",
                zh: "打不开选文件的窗口：{0}",
                zhTc: "無法開啟選擇檔案的視窗：{0}",
                ja: "ファイル選択画面を開けません：{0}");

            loc.Register(StatusOpenFailed, "Could not open the Mods folder: {0}",
                zh: "打不开 Mods 文件夹：{0}",
                zhTc: "無法開啟 Mods 資料夾：{0}",
                ja: "Modsフォルダーを開けません：{0}");

            loc.Register(NoteNotAZip, "{0} is not a zip file, or it is damaged.",
                zh: "{0} 不是 zip 文件，或者已经损坏。",
                zhTc: "{0} 不是 zip 檔案，或已經損壞。",
                ja: "{0} はzipファイルではないか、壊れています。");

            loc.Register(NoteNoPackage, "No mod found in {0} (no About/About.xml and no .cmod).",
                zh: "{0} 里没有模组（没有 About/About.xml，也没有 .cmod）。",
                zhTc: "{0} 裡沒有模組（沒有 About/About.xml，也沒有 .cmod）。",
                ja: "{0} にMODが見つかりません（About/About.xml も .cmod もありません）。");

            loc.Register(NoteLoaderFiles, "This is CradleLoader or BepInEx itself ({0}). Close the game and extract it into the game folder.",
                zh: "这是 CradleLoader 或 BepInEx 本体（{0}），请关掉游戏后解压到游戏目录。",
                zhTc: "這是 CradleLoader 或 BepInEx 本體（{0}），請關閉遊戲後解壓縮到遊戲目錄。",
                ja: "これは CradleLoader または BepInEx 本体です（{0}）。ゲームを終了してからゲームフォルダーに展開してください。");

            loc.Register(NotePluginFiles, "BepInEx plugin files ({0}, {1} dll in all) cannot be installed in game; follow the author's instructions.",
                zh: "BepInEx 插件文件（{0} 等 {1} 个 dll）游戏里装不了，请按作者的说明手动安装。",
                zhTc: "BepInEx 外掛檔案（{0} 等 {1} 個 dll）無法在遊戲中安裝，請依作者的說明手動安裝。",
                ja: "BepInEx プラグインのファイル（{0} など dll {1} 個）はゲーム内でインストールできません。作者の説明に従ってください。");

            loc.Register(NoteOtherGameVersion, "{0} is for game version {1}, not this one.",
                zh: "{0} 是给游戏 {1} 版本的，和现在的版本不一样。",
                zhTc: "{0} 是給遊戲 {1} 版本用的，與目前的版本不同。",
                ja: "{0} はゲームのバージョン {1} 用で、今のバージョンとは違います。");

            loc.Register(NoteInvalidPackage, "{0}: {1}",
                zh: "{0} 有问题：{1}",
                zhTc: "{0} 有問題：{1}",
                ja: "{0} に問題があります：{1}");

            loc.Register(NoteDuplicateId, "{0} is in the zip twice; only the newer one is installed.",
                zh: "{0} 在 zip 里有两份，只装版本高的。",
                zhTc: "{0} 在 zip 裡有兩份，只安裝版本較高的。",
                ja: "{0} がzip内に2つあります。新しい方だけインストールします。");

            loc.Register(NoteUnsafePath, "The zip has an unsafe path ({0}); nothing was installed.",
                zh: "zip 里有不安全的路径（{0}），一个都没装。",
                zhTc: "zip 裡有不安全的路徑（{0}），全部都沒有安裝。",
                ja: "zip に安全でないパスがあります（{0}）。何もインストールしていません。");

            loc.Register(NoteTooLarge, "{0} is too large or has too many files.",
                zh: "{0} 太大或者文件太多。",
                zhTc: "{0} 太大或檔案太多。",
                ja: "{0} は大きすぎるか、ファイルが多すぎます。");

            loc.Register(InstallPromptTitle, "Install {0} mod(s) into the Mods folder?",
                zh: "把下面 {0} 个模组装进 Mods 文件夹？",
                zhTc: "把下面 {0} 個模組裝進 Mods 資料夾？",
                ja: "次の {0} 件のMODを Mods フォルダーに入れますか？");

            loc.Register(InstallActionNew, "(new)",
                zh: "（新装）",
                zhTc: "（新安裝）",
                ja: "（新規）");

            loc.Register(InstallActionUpdate, "(update from v{0})",
                zh: "（更新，原来是 v{0}）",
                zhTc: "（更新，原本是 v{0}）",
                ja: "（v{0} から更新）");

            loc.Register(InstallActionReinstall, "(same version again)",
                zh: "（同一版本重装）",
                zhTc: "（同版本重新安裝）",
                ja: "（同じバージョンを再インストール）");

            loc.Register(InstallActionDowngrade, "(DOWNGRADE from v{0})",
                zh: "（降级！原来是 v{0}）",
                zhTc: "（降級！原本是 v{0}）",
                ja: "（ダウングレード！元は v{0}）");

            loc.Register(InstallWarnCode, "   Contains code: only install mods from sources you trust.",
                zh: "   含代码，只装信任来源的模组。",
                zhTc: "   含程式碼，只安裝信任來源的模組。",
                ja: "   コードを含みます。信頼できる配布元のMODだけを入れてください。");

            loc.Register(InstallWarnMissing, "   Needs {0}, which is not installed.",
                zh: "   需要 {0}，现在没装。",
                zhTc: "   需要 {0}，目前沒有安裝。",
                ja: "   {0} が必要ですが、入っていません。");

            loc.Register(InstallWarnOutdated, "   Needs {0}, but version {1} is installed.",
                zh: "   需要 {0}，但装的是 {1} 版。",
                zhTc: "   需要 {0}，但安裝的是 {1} 版。",
                ja: "   {0} が必要ですが、入っているのは {1} です。");

            loc.Register(InstallWarnConflict, "   Same Id as a BepInEx plugin: it will not load until that plugin is disabled below.",
                zh: "   和一个 BepInEx 插件的 Id 相同：要在下面禁用那个插件才会加载。",
                zhTc: "   與一個 BepInEx 外掛的 Id 相同：要在下方停用該外掛才會載入。",
                ja: "   BepInEx プラグインと Id が同じです。下でそのプラグインを無効にするまで読み込まれません。");

            loc.Register(InstallWarnReplaces, "   Deletes {0}",
                zh: "   会删掉 {0}",
                zhTc: "   會刪除 {0}",
                ja: "   {0} を削除します");

            loc.Register(InstallSkipped, "Not installed: ",
                zh: "不装：",
                zhTc: "不安裝：",
                ja: "インストールしない：");

            loc.Register(InstallMore, "…and {0} more line(s)",
                zh: "……还有 {0} 行",
                zhTc: "……還有 {0} 行",
                ja: "…ほか {0} 行");

            loc.Register(InstallSummaryCode, "In total, {0} package(s) contain code: only install mods from sources you trust.",
                zh: "共 {0} 个包含代码，只装信任来源的模组。",
                zhTc: "共 {0} 個包含程式碼，只安裝信任來源的模組。",
                ja: "コードを含むパッケージが {0} 個あります。信頼できる配布元のMODだけを入れてください。");

            loc.Register(InstallSummaryReplaces, "In total, {0} old file(s) will be deleted.",
                zh: "共会删掉 {0} 个旧文件。",
                zhTc: "共會刪除 {0} 個舊檔案。",
                ja: "古いファイルを合計 {0} 個削除します。");

            loc.Register(InstallSummaryMissing, "{0} package(s) need mods that are not installed or too old.",
                zh: "{0} 个包需要的模组没装或版本太旧。",
                zhTc: "{0} 個包需要的模組沒有安裝或版本太舊。",
                ja: "{0} 個のパッケージに必要なMODが入っていないか、古すぎます。");

            loc.Register(InstallSummaryConflict, "{0} package(s) have the same Id as a BepInEx plugin.",
                zh: "{0} 个包和 BepInEx 插件的 Id 相同。",
                zhTc: "{0} 個包與 BepInEx 外掛的 Id 相同。",
                ja: "{0} 個のパッケージが BepInEx プラグインと同じ Id です。");

            loc.Register(InstallPromptFooter, "Files are written now; the mods take effect after a restart.",
                zh: "文件现在就写进去，重启后生效。",
                zhTc: "檔案會立即寫入，重新啟動後生效。",
                ja: "ファイルはすぐに書き込まれ、再起動後に反映されます。");

            loc.Register(InstallConfirm, "Install",
                zh: "安装",
                zhTc: "安裝",
                ja: "インストール");

            loc.Register(InstallCancel, "Cancel",
                zh: "取消",
                zhTc: "取消",
                ja: "キャンセル");

            loc.Register(InstallNothing, "Nothing to install from {0}.",
                zh: "{0} 里没有能装的模组。",
                zhTc: "{0} 裡沒有可以安裝的模組。",
                ja: "{0} にはインストールできるMODがありません。");

            loc.Register(InstallResultErrors, "Some of it did not work:",
                zh: "有些没成功：",
                zhTc: "有些沒有成功：",
                ja: "うまくいかなかったものがあります：");

            loc.Register(InstallFailedLine, "· {0} was not installed: {1}",
                zh: "· {0} 没装上：{1}",
                zhTc: "· {0} 沒有裝上：{1}",
                ja: "· {0} をインストールできませんでした：{1}");

            loc.Register(InstallNotRemovedLine, "· Could not delete the old {0}: {1}",
                zh: "· 旧的 {0} 删不掉：{1}",
                zhTc: "· 舊的 {0} 無法刪除：{1}",
                ja: "· 古い {0} を削除できませんでした：{1}");

            loc.Register(InstalledNew, "  (new — after restart)",
                zh: "  （新装，重启后生效）",
                zhTc: "  （新安裝，重新啟動後生效）",
                ja: "  （新規・再起動後に反映）");

            loc.Register(InstalledUpdate, "  (updated from v{0} — after restart)",
                zh: "  （从 v{0} 更新，重启后生效）",
                zhTc: "  （從 v{0} 更新，重新啟動後生效）",
                ja: "  （v{0} から更新・再起動後に反映）");

            loc.Register(InstalledReinstall, "  (reinstalled — after restart)",
                zh: "  （重装，重启后生效）",
                zhTc: "  （重新安裝，重新啟動後生效）",
                ja: "  （再インストール・再起動後に反映）");

            loc.Register(InstalledDowngrade, "  (downgraded from v{0} — after restart)",
                zh: "  （从 v{0} 降级，重启后生效）",
                zhTc: "  （從 v{0} 降級，重新啟動後生效）",
                ja: "  （v{0} からダウングレード・再起動後に反映）");

            loc.Register(DetailRemoved, "Deleted: ",
                zh: "删掉了：",
                zhTc: "已刪除：",
                ja: "削除：");

            loc.Register(RowReplaced, "  (replaced)",
                zh: "  （已被替换）",
                zhTc: "  （已被取代）",
                ja: "  （置き換え済み）");

            loc.Register(DetailReplaced, "Replaced by the version installed from zip (takes effect after restart)",
                zh: "已被从 zip 装的版本替换（重启后生效）",
                zhTc: "已被從 zip 安裝的版本取代（重新啟動後生效）",
                ja: "zipからインストールしたバージョンに置き換え済み（再起動後に反映）");

            loc.Register(SectionPlugins, "BepInEx plugins",
                zh: "BepInEx 插件",
                zhTc: "BepInEx 外掛",
                ja: "BepInEx プラグイン");

            loc.Register(PluginsNote, "Only enable/disable here; install and remove plugins by hand.",
                zh: "这里只能启用或禁用，安装、删除插件请手动。",
                zhTc: "這裡只能啟用或停用，安裝、刪除外掛請手動進行。",
                ja: "ここでは有効/無効の切り替えのみ。追加と削除は手動で。");

            loc.Register(PluginsEmpty, "(no other BepInEx plugins)",
                zh: "（没有别的 BepInEx 插件）",
                zhTc: "（沒有其他 BepInEx 外掛）",
                ja: "（ほかの BepInEx プラグインはありません）");

            loc.Register(PluginDetailGuid, "GUID: ",
                zh: "GUID：",
                zhTc: "GUID：",
                ja: "GUID：");

            loc.Register(PluginDetailFile, "File: ",
                zh: "文件：",
                zhTc: "檔案：",
                ja: "ファイル：");

            loc.Register(PluginDetailLoaded, "Loaded",
                zh: "已加载",
                zhTc: "已載入",
                ja: "読み込み済み");

            loc.Register(PluginDetailNotLoaded, "Enabled but not loaded: see BepInEx\\LogOutput.log",
                zh: "启用了但没加载，原因见 BepInEx\\LogOutput.log",
                zhTc: "已啟用但沒有載入，原因見 BepInEx\\LogOutput.log",
                ja: "有効ですが読み込まれていません。BepInEx\\LogOutput.log を確認してください");

            loc.Register(PluginDetailDependents, "Needed by: {0}",
                zh: "依赖它的：{0}",
                zhTc: "依賴它的：{0}",
                ja: "これを必要とするもの：{0}");

            loc.Register(PluginDetailDependentsWarn, "Disabling it also stops: {0}",
                zh: "禁用后这些也不会加载：{0}",
                zhTc: "停用後這些也不會載入：{0}",
                ja: "無効にすると次も読み込まれません：{0}");

            loc.Register(PromptInstalledNote, "Mods installed from zip are already in the Mods folder; Cancel does not undo that.",
                zh: "从 zip 装的模组已经在 Mods 文件夹里了，取消不会撤回。",
                zhTc: "從 zip 安裝的模組已經在 Mods 資料夾裡，取消也不會復原。",
                ja: "zipからインストールしたMODはすでに Mods フォルダーにあります。キャンセルしても元に戻りません。");
        }
    }
}
