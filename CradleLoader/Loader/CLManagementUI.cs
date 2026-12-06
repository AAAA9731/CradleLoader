using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CradleLoader.Infra;
using CradleLoader.Localization;
using CradleLoader.Loader.Packages;
using CradleLoader.Title;
using CradleLoader.UI;
using nel;
using XX;

namespace CradleLoader.Loader
{
    /// <summary>标题菜单"设置"按钮后的"CradleLoader"模组管理页：列出 <c>Mods/</c> 下各模组包的启停状态并可切换，BepInEx 插件 dll 一节只能启停，顶部可以从 zip 安装。界面由 <c>ModManager.cui</c> 描述（生成类 <see cref="MODMANAGER"/>），数据和逻辑在 <see cref="ModManagerViewModel"/>。模组包的启停改动只缓存在内存里，点"确定"才改名落盘并重启游戏；"取消"放弃改动。</summary>
    internal static class CLManagementUI
    {
        /// <summary>按钮键就是产品名的 <c>&amp;&amp;key</c>：原版按钮经 <c>TX.getTX</c> 查表，由 <see cref="Localization.Patch.Patch_TX_getTX"/> 按当前语言给出产品名（中文为"摇篮模组"）。</summary>
        const string ButtonName = CLStrings.Name;

        /// <summary>确认窗弹着时的操作提示行：此刻取消键的含义是"退回列表"。每次用时现拼，玩家可能随时在标题画面换语言。</summary>
        static string PromptHint =>
            $"{KeyHint.Cancel} {CLAPI.Localization.Text(ModManagerStrings.CmdBack)}";

        /// <summary>页面实例，第一次打开时建出来，之后复用（视图模型跟着留着）。</summary>
        static MODMANAGER cui;

        /// <summary>页面的运行时：显示、隐藏、构建都经它。</summary>
        static CUIRuntime runtime;

        /// <summary>"需要重启"确认框；没弹过或已经关掉时为 null 或 <see cref="CuiDialogHandle.IsOpen"/> 为 false。</summary>
        static CuiDialogHandle prompt;

        static bool isOpen;

        /// <summary>选好的 zip 分析完、等玩家在安装确认框里同意的结果；没有时为 null。</summary>
        static ZipAnalysis pendingInstall;

        /// <summary>上一次选 zip 的文件夹，下次对话框从这里开始。</summary>
        static string lastZipDirectory;

        /// <summary>登记标题菜单入口按钮；<c>insertIndex: 3</c> 把它放在"设置"后面，与其它模组何时注册按钮无关。</summary>
        internal static void RegisterButton()
        {
            // 文案传本地化键，由主菜单在显示时解析，跟随玩家可能已切换的语言；提示行按这两个按钮自动拼出。
            CLAPI.MainMenu.AddWindowButton(ButtonName, new MainMenuWindow(Open, () => isOpen, OnCancel)
            {
                OnSubmit = RequestApply,
                SubmitLabel = ModManagerStrings.CmdSubmit,
                CancelLabel = ModManagerStrings.CmdCancel,
            }, insertIndex: 3);
        }

        /// <summary>取消键与底部"取消"按钮。确认窗弹着时只作用于确认窗本身（此时底部按钮条已收起，只可能是取消键），不越过它去关页面。</summary>
        static void OnCancel()
        {
            if (prompt?.IsOpen == true)
            {
                prompt.Close();
                if (pendingInstall != null)
                {
                    CancelInstall();
                }
                else
                {
                    BackToList();
                }

                return;
            }

            CancelAll();
        }

        /// <summary>第一次打开时建出页面；每次打开都从磁盘现状重新开始，不继承上次被放弃的改动。</summary>
        static void Open()
        {
            if (cui == null)
            {
                cui = new MODMANAGER();
                runtime = new CUIRuntime(cui);
            }

            cui.ViewModel.Reset();
            runtime.Show();
            isOpen = true;
        }

        /// <summary>
        /// 底部"确定"：有要重启才生效的改动（含之前确定时已经改好名的、本次从 zip 装的）就弹确认窗。
        /// 没有的话直接关页面，但要先把还没落盘的待办落盘：期望状态和启动时一样，可之前确定时已经改好名的又被玩家改回来了
        /// （比如 A 改名成功、B 失败，回到列表后取消 B、把 A 勾回启用），这种情况不用重启，却得先改名，否则关页面后磁盘上的状态和列表对不上。
        /// 改名失败就留在列表，失败原因已经显示在各行上。
        /// </summary>
        static void RequestApply()
        {
            if (cui.ViewModel.RestartCount == 0)
            {
                if (cui.ViewModel.HasPending && !cui.ViewModel.ApplyPending())
                {
                    return;
                }

                Close();
                return;
            }

            ShowRestartPrompt();
        }

        /// <summary>底部"取消"（以及取消键）：无条件放弃本次全部改动并关页面，不反问。</summary>
        static void CancelAll()
        {
            cui.ViewModel.Reset();
            Close();
        }

        static void Close()
        {
            // 还没确认的 zip 分析结果，连同它的临时文件一起丢掉。
            if (pendingInstall != null)
            {
                ModZipInstaller.Discard(pendingInstall);
                pendingInstall = null;
            }

            prompt?.Close();
            prompt = null;

            // 搜索留到下次打开会让玩家对着半过滤的列表发懵。
            cui.ViewModel.Query = "";
            if (runtime.State == CUIState.Shown)
            {
                runtime.Hide();
            }

            isOpen = false;

            // 不必通知主菜单：它每帧探测 IsOpen，isOpen 变 false 后自动归位（按钮条也随之恢复）。
        }

        /// <summary>弹出确认框前收起主列表（确认框只拦住自己，下面的按钮仍能点），并把底部按钮条收起，只留确认框自己的两个按钮。</summary>
        static void ShowRestartPrompt()
        {
            ModManagerViewModel vm = cui.ViewModel;
            string message = string.Format(CLAPI.Localization.Text(ModManagerStrings.PromptMessage), vm.RestartCount);
            if (vm.InstalledCount > 0)
            {
                message += "\n" + CLAPI.Localization.Text(ModManagerStrings.PromptInstalledNote);
            }

            runtime.Hide();
            CLAPI.MainMenu.SuppressCommandBar(PromptHint);

            prompt = CuiDialog.Confirm(
                message,
                ConfirmRestartPrompt,
                BackToList,
                ModManagerStrings.PromptConfirm,
                ModManagerStrings.PromptCancel);
        }

        /// <summary>确认框"确定"：把缓存的改动落到磁盘，成功就关页面并退出游戏。</summary>
        static void ConfirmRestartPrompt()
        {
            if (!cui.ViewModel.ApplyPending())
            {
                // 有改名失败的：不能吞掉错误退出游戏，退回列表把失败原因展示出来，让玩家能重试。
                BackToList();
                return;
            }

            Close();
            CLAPI.MainMenu.QuitGame();
        }

        /// <summary>收起确认框之后把主列表和底部按钮条放回来（确认框"取消"也走这里，缓存的改动原样留着）。</summary>
        static void BackToList()
        {
            CLAPI.MainMenu.RestoreCommandBar();
            runtime.Show();
        }

        /// <summary>"从 zip 安装…"按钮（视图模型的 InstallZip 命令调它）：选文件、分析；有能装的弹确认框，一个都装不了就用提示框说明原因，都不动 Mods。</summary>
        internal static void StartZipInstall()
        {
            ModManagerViewModel vm = cui.ViewModel;
            if (!FileDialog.IsSupported)
            {
                vm.SetInstallStatus(CLAPI.Localization.Text(ModManagerStrings.StatusNotWindows));
                return;
            }

            string path = FileDialog.OpenFile(
                CLAPI.Localization.Text(ModManagerStrings.DialogTitle),
                CLAPI.Localization.Text(ModManagerStrings.DialogFilter),
                "*.zip;*.cmod",
                lastZipDirectory,
                out string error);
            if (path == null)
            {
                // 玩家取消时 error 为 null，什么都不做。
                if (error != null)
                {
                    vm.SetInstallStatus(string.Format(CLAPI.Localization.Text(ModManagerStrings.StatusDialogFailed), error));
                }

                return;
            }

            lastZipDirectory = Path.GetDirectoryName(path);

            // 这次已加载的全部插件 GUID 和版本（查缺依赖、依赖的版本范围用；GUID 重复时保留第一个），
            // 以及下次启动还启用的普通插件 GUID（查 Id 撞车用）。
            var loadedVersions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var plugin in CLAPI.Modules.Plugins)
            {
                if (plugin.Metadata.GUID != null && !loadedVersions.ContainsKey(plugin.Metadata.GUID))
                {
                    loadedVersions.Add(plugin.Metadata.GUID, plugin.Metadata.Version.ToString());
                }
            }

            var pluginGuids = new HashSet<string>(
                PluginFileRegistry.All.Where(f => f.EnabledNext).SelectMany(f => f.Plugins).Select(p => p.Guid).Where(g => g != null),
                StringComparer.OrdinalIgnoreCase);

            ZipAnalysis analysis = ModZipInstaller.Analyze(
                path, GameVersionGuard.BuiltFor ?? GameVersionGuard.Running, ModLayout.ModsDir, ModLayout.InstallTempDir,
                loadedVersions.Keys, pluginGuids, loadedVersions);
            if (analysis.Packages.Count == 0)
            {
                ModZipInstaller.Discard(analysis);
                ShowNotice(BuildNothingMessage(analysis));
                return;
            }

            ShowInstallPrompt(analysis);
        }

        /// <summary>弹出安装确认框：和重启确认框一样先收起主列表与底部按钮条。</summary>
        static void ShowInstallPrompt(ZipAnalysis analysis)
        {
            pendingInstall = analysis;
            runtime.Hide();
            CLAPI.MainMenu.SuppressCommandBar(PromptHint);

            prompt = CuiDialog.Confirm(
                BuildInstallMessage(analysis),
                ConfirmInstall,
                CancelInstall,
                ModManagerStrings.InstallConfirm,
                ModManagerStrings.InstallCancel);
        }

        /// <summary>安装确认框"安装"：确认框已经关掉，把分析好的包写进 Mods，再按结果写状态行；有出错的弹提示框说明。</summary>
        static void ConfirmInstall()
        {
            ZipAnalysis analysis = pendingInstall;
            pendingInstall = null;
            if (analysis == null)
            {
                BackToList();
                return;
            }

            ZipInstallResult result = ModZipInstaller.Install(analysis, ModLayout.ModsDir);
            ModZipInstaller.Discard(analysis);
            cui.ViewModel.AddInstalled(result);

            string zipName = Path.GetFileName(analysis.ZipPath);
            foreach (ZipPackage package in result.Installed)
            {
                Plugin.Logger.LogInfo($"[CradleLoader] Installed mod package '{package.Id}' {package.Version} from {zipName} as {package.TargetFileName}.");
            }

            foreach ((ZipPackage package, string error) in result.Failed)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] Could not install mod package '{package.Name}' from {zipName}: {error}");
            }

            foreach ((string path, string error) in result.NotRemoved)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] Could not remove old file '{path}' replaced by a package installed from {zipName}: {error}");
            }

            if (result.Failed.Count == 0 && result.NotRemoved.Count == 0)
            {
                cui.ViewModel.SetInstallStatus(string.Format(CLAPI.Localization.Text(ModManagerStrings.StatusInstalled), result.Installed.Count));
                BackToList();
                return;
            }

            cui.ViewModel.SetInstallStatus(result.Installed.Count > 0
                ? string.Format(CLAPI.Localization.Text(ModManagerStrings.StatusInstalled), result.Installed.Count)
                : string.Format(CLAPI.Localization.Text(ModManagerStrings.StatusInstallFailed), result.Failed.Count));
            ShowNotice(BuildResultMessage(result));
        }

        /// <summary>安装确认框"取消"（以及取消键）：丢掉分析结果和临时文件，什么都不装，退回列表。</summary>
        static void CancelInstall()
        {
            if (pendingInstall != null)
            {
                ModZipInstaller.Discard(pendingInstall);
                pendingInstall = null;
            }

            BackToList();
        }

        /// <summary>只有一个按钮的提示框（zip 装不了、装完有出错），按钮关掉后退回列表。</summary>
        static void ShowNotice(string message)
        {
            runtime.Hide();
            CLAPI.MainMenu.SuppressCommandBar(PromptHint);
            prompt = CuiDialog.Notice(message, BackToList);
        }

        /// <summary>列表行与详情浮窗共用的标题：展示名，有版本号时后缀 <c>  v版本</c>。</summary>
        internal static string Headline(ModPackage package)
        {
            return package.Version == null ? package.Name : $"{package.Name}  v{package.Version}";
        }

        /// <summary>本次启动没加载上、需要向玩家说明原因的状态；单纯禁用不算，那是玩家自己关的。</summary>
        internal static bool HasProblem(ModPackage package)
        {
            return package.State is ModPackageState.Invalid
                or ModPackageState.Failed or ModPackageState.NotLoaded;
        }

        /// <summary>zip 里没装的一项的说明：按原因套对应的文案；英文的长句（Detail）截到 100 字。</summary>
        internal static string Describe(ZipNote note, string zipFileName)
        {
            string subject = string.IsNullOrEmpty(note.Subject) ? zipFileName : note.Subject;
            string detail = note.Detail ?? "";
            if (note.Kind is ZipNoteKind.NotAZip or ZipNoteKind.InvalidPackage)
            {
                detail = ModRowViewModel.Clip(detail, 100);
            }

            string key = note.Kind switch
            {
                ZipNoteKind.NotAZip => ModManagerStrings.NoteNotAZip,
                ZipNoteKind.NoPackage => ModManagerStrings.NoteNoPackage,
                ZipNoteKind.LoaderFiles => ModManagerStrings.NoteLoaderFiles,
                ZipNoteKind.PluginFiles => ModManagerStrings.NotePluginFiles,
                ZipNoteKind.OtherGameVersion => ModManagerStrings.NoteOtherGameVersion,
                ZipNoteKind.InvalidPackage => ModManagerStrings.NoteInvalidPackage,
                ZipNoteKind.DuplicateId => ModManagerStrings.NoteDuplicateId,
                ZipNoteKind.UnsafePath => ModManagerStrings.NoteUnsafePath,
                ZipNoteKind.TooLarge => ModManagerStrings.NoteTooLarge,
                _ => throw new ArgumentOutOfRangeException(nameof(note), note.Kind, null),
            };
            return string.Format(CLAPI.Localization.Text(key), subject, detail);
        }

        /// <summary>
        /// 安装确认框正文：第一行是包数，之后每个包一行（版本、动作、警告）、没装的项一行一条，最后一行说明写入后要重启。
        /// 警告行超过行数上限被截断时，截断行之后补几行按整个 zip 计数的摘要（含代码、会删旧文件、缺依赖、和插件 Id 相同），免得这些提示被截掉看不见。
        /// </summary>
        static string BuildInstallMessage(ZipAnalysis analysis)
        {
            var body = new List<string>();
            foreach (ZipPackage package in analysis.Packages)
            {
                body.Add("· " + package.Name + " v" + package.Version + " " + InstallActionText(package));
                if (package.HasCode)
                {
                    body.Add(CLAPI.Localization.Text(ModManagerStrings.InstallWarnCode));
                }

                if (package.MissingDependencies.Count != 0)
                {
                    body.Add(string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallWarnMissing), string.Join(", ", package.MissingDependencies)));
                }

                foreach ((string dependency, string installed) in package.OutdatedDependencies)
                {
                    body.Add(string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallWarnOutdated), dependency, installed));
                }

                if (package.ConflictsWithPlugin)
                {
                    body.Add(CLAPI.Localization.Text(ModManagerStrings.InstallWarnConflict));
                }

                if (package.Replaces.Count != 0)
                {
                    body.Add(string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallWarnReplaces), string.Join(", ", package.Replaces.Select(p => Path.GetFileName(p)))));
                }
            }

            string zipName = Path.GetFileName(analysis.ZipPath);
            foreach (ZipNote note in analysis.Notes)
            {
                body.Add(CLAPI.Localization.Text(ModManagerStrings.InstallSkipped) + Describe(note, zipName));
            }

            var lines = new List<string> { string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallPromptTitle), analysis.Packages.Count) };
            lines.AddRange(Limit(body, 7));
            if (body.Count > 7)
            {
                // 截断后前面包的警告看不见了，按整个 zip 的计数补摘要；计数为 0 的不写，免得空话占行。
                int codeCount = analysis.Packages.Count(package => package.HasCode);
                int replaceCount = analysis.Packages.Sum(package => package.Replaces.Count);
                int missingCount = analysis.Packages.Count(package => package.MissingDependencies.Count != 0 || package.OutdatedDependencies.Count != 0);
                int conflictCount = analysis.Packages.Count(package => package.ConflictsWithPlugin);
                if (codeCount != 0)
                {
                    lines.Add(string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallSummaryCode), codeCount));
                }

                if (replaceCount != 0)
                {
                    lines.Add(string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallSummaryReplaces), replaceCount));
                }

                if (missingCount != 0)
                {
                    lines.Add(string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallSummaryMissing), missingCount));
                }

                if (conflictCount != 0)
                {
                    lines.Add(string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallSummaryConflict), conflictCount));
                }
            }

            lines.Add(CLAPI.Localization.Text(ModManagerStrings.InstallPromptFooter));
            return string.Join("\n", lines);
        }

        /// <summary>整个 zip 一个包都装不了时的提示框正文：第一行说明文件名，之后是每个没装的原因。</summary>
        static string BuildNothingMessage(ZipAnalysis analysis)
        {
            string zipName = Path.GetFileName(analysis.ZipPath);
            var lines = new List<string> { string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallNothing), zipName) };
            lines.AddRange(Limit(analysis.Notes.Select(note => Describe(note, zipName)).ToList(), 7));
            return string.Join("\n", lines);
        }

        /// <summary>装完有出错时的提示框正文：第一行说明，之后每个没装上的包、删不掉的旧文件各一行（英文的原因截到 100 字，行数和别的提示框一样有上限）。</summary>
        static string BuildResultMessage(ZipInstallResult result)
        {
            var body = new List<string>();
            foreach ((ZipPackage package, string error) in result.Failed)
            {
                body.Add(string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallFailedLine), package.Name, ModRowViewModel.Clip(error, 100)));
            }

            foreach ((string path, string error) in result.NotRemoved)
            {
                body.Add(string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallNotRemovedLine), Path.GetFileName(path), ModRowViewModel.Clip(error, 100)));
            }

            var lines = new List<string> { CLAPI.Localization.Text(ModManagerStrings.InstallResultErrors) };
            lines.AddRange(Limit(body, 7));
            return string.Join("\n", lines);
        }

        /// <summary>包的动作说明：新装，或者同 Id 的旧包在时的更新、重装、降级（后两者带旧版本号）。</summary>
        static string InstallActionText(ZipPackage package)
        {
            return package.Action switch
            {
                ZipPackageAction.New => CLAPI.Localization.Text(ModManagerStrings.InstallActionNew),
                ZipPackageAction.Update => string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallActionUpdate), package.OldVersion),
                ZipPackageAction.Reinstall => CLAPI.Localization.Text(ModManagerStrings.InstallActionReinstall),
                ZipPackageAction.Downgrade => string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallActionDowngrade), package.OldVersion),
                _ => throw new ArgumentOutOfRangeException(nameof(package), package.Action, null),
            };
        }

        /// <summary>提示框正文超过 <paramref name="max"/> 行时只留前 <c>max - 1</c> 行，最后一行写还剩几行（<c>InstallMore</c>）。</summary>
        static List<string> Limit(List<string> lines, int max)
        {
            if (lines.Count <= max)
            {
                return lines;
            }

            var kept = lines.Take(max - 1).ToList();
            kept.Add(string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallMore), lines.Count - (max - 1)));
            return kept;
        }
    }
}
