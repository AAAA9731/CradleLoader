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
    /// <summary>The "CradleLoader" mod manager page after the title menu's "Settings" button: lists the enabled state of each mod package under <c>Mods/</c> and lets the player toggle it; the BepInEx plugin DLL section can only be toggled; packages can be installed from zip at the top. The UI is described by <c>ModManager.cui</c> (generated class <see cref="MODMANAGER"/>), data and logic are in <see cref="ModManagerViewModel"/>. Mod package toggles are only cached in memory; "OK" renames them on disk and restarts the game, "Cancel" discards them.</summary>
    internal static class CLManagementUI
    {
        /// <summary>The button key is the product name's <c>&amp;&amp;key</c>: vanilla buttons look it up through <c>TX.getTX</c>, and <see cref="Localization.Patch.Patch_TX_getTX"/> returns the product name in the current language (localized in Chinese).</summary>
        const string ButtonName = CLStrings.Name;

        /// <summary>Control hint line while the confirm dialog is open: the cancel key now means "back to the list". Built on each use, since the player may switch language on the title screen at any time.</summary>
        static string PromptHint =>
            $"{KeyHint.Cancel} {CLAPI.Localization.Text(ModManagerStrings.CmdBack)}";

        /// <summary>Page instance, built on first open and reused afterwards (the view model stays with it).</summary>
        static MODMANAGER cui;

        /// <summary>Runtime of the page: showing, hiding and building all go through it.</summary>
        static CUIRuntime runtime;

        /// <summary>The "restart required" confirm dialog; null or <see cref="CuiDialogHandle.IsOpen"/> false when never shown or already closed.</summary>
        static CuiDialogHandle prompt;

        static bool isOpen;

        /// <summary>Analysis of the picked zip waiting for the player to agree in the install confirm dialog; null when there is none.</summary>
        static ZipAnalysis pendingInstall;

        /// <summary>Folder of the last picked zip; the next dialog starts there.</summary>
        static string lastZipDirectory;

        /// <summary>Registers the title menu entry button; <c>insertIndex: 3</c> puts it after "Settings", regardless of when other mods register buttons.</summary>
        internal static void RegisterButton()
        {
            // Text is passed as localization keys and resolved by the main menu when shown, following a language the player may have switched to; the hint line is built from these two buttons.
            CLAPI.MainMenu.AddWindowButton(ButtonName, new MainMenuWindow(Open, () => isOpen, OnCancel)
            {
                OnSubmit = RequestApply,
                SubmitLabel = ModManagerStrings.CmdSubmit,
                CancelLabel = ModManagerStrings.CmdCancel,
            }, insertIndex: 3);
        }

        /// <summary>Cancel key and bottom "Cancel" button. While the confirm dialog is open it acts only on the dialog (the bottom button bar is hidden then, so it can only be the cancel key) and does not close the page past it.</summary>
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

        /// <summary>Builds the page on first open; every open starts again from the current disk state, without carrying over changes discarded last time.</summary>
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
        /// Bottom "OK": if there are changes that need a restart (including those already renamed on an earlier OK and packages installed from zip this run), shows the confirm dialog.
        /// Otherwise closes the page, but first writes pending changes to disk: the desired state equals the launch state, yet something renamed on an earlier OK was switched back by the player
        /// (e.g. A renamed successfully and B failed; back in the list B was canceled and A re-enabled); no restart is needed, but the rename must happen, or the disk would not match the list after closing.
        /// If a rename fails the page stays on the list; failure reasons are already shown on the rows.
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

        /// <summary>Bottom "Cancel" (and the cancel key): discards all changes unconditionally and closes the page, without asking.</summary>
        static void CancelAll()
        {
            cui.ViewModel.Reset();
            Close();
        }

        static void Close()
        {
            // Discard the unconfirmed zip analysis together with its temporary files.
            if (pendingInstall != null)
            {
                ModZipInstaller.Discard(pendingInstall);
                pendingInstall = null;
            }

            prompt?.Close();
            prompt = null;

            // Keeping the search until next open would leave the player puzzled by a half-filtered list.
            cui.ViewModel.Query = "";
            if (runtime.State == CUIState.Shown)
            {
                runtime.Hide();
            }

            isOpen = false;

            // No need to notify the main menu: it polls IsOpen every frame and returns to normal once isOpen is false (the button bar is restored with it).
        }

        /// <summary>Before showing a confirm dialog, hides the main list (the dialog only blocks itself; buttons below would still be clickable) and the bottom button bar, leaving only the dialog's own two buttons.</summary>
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

        /// <summary>Confirm dialog "OK": writes cached changes to disk; on success closes the page and quits the game.</summary>
        static void ConfirmRestartPrompt()
        {
            if (!cui.ViewModel.ApplyPending())
            {
                // Some renames failed: do not swallow the error and quit; go back to the list and show the reasons so the player can retry.
                BackToList();
                return;
            }

            Close();
            CLAPI.MainMenu.QuitGame();
        }

        /// <summary>After the confirm dialog closes, brings back the main list and the bottom button bar (the dialog's "Cancel" also comes here; cached changes stay as they are).</summary>
        static void BackToList()
        {
            CLAPI.MainMenu.RestoreCommandBar();
            runtime.Show();
        }

        /// <summary>"Install from zip..." button (called by the view model's InstallZip command): picks a file and analyzes it; shows the confirm dialog if something can be installed, or a message dialog with the reasons if nothing can; Mods is not touched either way.</summary>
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
                // error is null when the player canceled; do nothing.
                if (error != null)
                {
                    vm.SetInstallStatus(string.Format(CLAPI.Localization.Text(ModManagerStrings.StatusDialogFailed), error));
                }

                return;
            }

            lastZipDirectory = Path.GetDirectoryName(path);

            // GUIDs and versions of all plugins loaded this run (for missing dependencies and dependency version ranges; the first is kept on duplicate GUIDs),
            // and GUIDs of plain plugins still enabled at next launch (for Id collisions).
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

        /// <summary>Shows the install confirm dialog: like the restart confirm dialog, hides the main list and the bottom button bar first.</summary>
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

        /// <summary>Install confirm dialog "Install": the dialog is already closed; writes the analyzed packages into Mods, then sets the status line from the result; shows a message dialog if anything failed.</summary>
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

        /// <summary>Install confirm dialog "Cancel" (and the cancel key): discards the analysis and temporary files, installs nothing, and returns to the list.</summary>
        static void CancelInstall()
        {
            if (pendingInstall != null)
            {
                ModZipInstaller.Discard(pendingInstall);
                pendingInstall = null;
            }

            BackToList();
        }

        /// <summary>Message dialog with a single button (zip cannot be installed, or errors after installing); the button closes it and returns to the list.</summary>
        static void ShowNotice(string message)
        {
            runtime.Hide();
            CLAPI.MainMenu.SuppressCommandBar(PromptHint);
            prompt = CuiDialog.Notice(message, BackToList);
        }

        /// <summary>Title shared by list rows and the detail popup: display name, suffixed with <c>  v&lt;version&gt;</c> when there is a version.</summary>
        internal static string Headline(ModPackage package)
        {
            return package.Version == null ? package.Name : $"{package.Name}  v{package.Version}";
        }

        /// <summary>Not loaded this launch with a reason to explain to the player; plain disabling does not count, since the player turned it off.</summary>
        internal static bool HasProblem(ModPackage package)
        {
            return package.State is ModPackageState.Invalid
                or ModPackageState.Failed or ModPackageState.NotLoaded;
        }

        /// <summary>Description of an item in the zip that is not installed: uses the text for its reason; long English sentences (Detail) are cut to 100 characters.</summary>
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
        /// Body of the install confirm dialog: the first line is the package count, then one line per package (version, action, warnings) and one per item not installed; the last line says a restart is needed after writing.
        /// When warning lines are cut at the line limit, a few summary lines counted over the whole zip (contains code, deletes old files, missing dependencies, same Id as a plugin) follow the cut line, so these warnings are not lost.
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
                // After cutting, warnings of earlier packages are no longer visible, so add a summary counted over the whole zip; zero counts are omitted to save lines.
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

        /// <summary>Message dialog body when no package in the zip can be installed: the first line names the file, then each reason something was not installed.</summary>
        static string BuildNothingMessage(ZipAnalysis analysis)
        {
            string zipName = Path.GetFileName(analysis.ZipPath);
            var lines = new List<string> { string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallNothing), zipName) };
            lines.AddRange(Limit(analysis.Notes.Select(note => Describe(note, zipName)).ToList(), 7));
            return string.Join("\n", lines);
        }

        /// <summary>Message dialog body when installing had errors: a first line, then one line per package not installed and per old file not deleted (English reasons cut to 100 characters; the line limit is the same as other dialogs).</summary>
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

        /// <summary>Action text of a package: new install, or update, reinstall or downgrade when an old package with the same Id exists (the last two include the old version).</summary>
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

        /// <summary>When the dialog body exceeds <paramref name="max"/> lines, keeps the first <c>max - 1</c> lines and writes how many remain in the last line (<c>InstallMore</c>).</summary>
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
