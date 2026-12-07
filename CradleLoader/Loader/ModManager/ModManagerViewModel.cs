using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CradleLoader.Infra;
using CradleLoader.Loader.Packages;
using CradleLoader.Localization;
using CradleLoader.UI;

namespace CradleLoader.Loader
{
    /// <summary>
    /// View model of the mod manager page (<see cref="MODMANAGER"/>): one <see cref="ModRowViewModel"/> per mod package row; enable/disable changes are only cached here,
    /// and are renamed on disk by <see cref="ApplyPending"/> only after the player clicks "OK" and agrees in the confirm dialog. The BepInEx plugin DLL section has one <see cref="PluginRowViewModel"/> per row,
    /// and packages installed from zip are listed above the list (<see cref="InstalledRowViewModel"/>). Opening the page and the confirm flow are in <see cref="CLManagementUI"/>.
    /// </summary>
    internal sealed class ModManagerViewModel : CuiViewModel
    {
        /// <summary>Enable/disable changes cached while the page is open, keyed by mod package object (reference equality); only entries differing from the package's current state are kept, so <c>Count == 0</c> means nothing pending.</summary>
        readonly Dictionary<ModPackage, bool> pending = new Dictionary<ModPackage, bool>();

        /// <summary>Reason of the last failed enable/disable, keyed by mod package object.</summary>
        readonly Dictionary<ModPackage, string> lastErrors = new Dictionary<ModPackage, string>();

        /// <summary>Whether each package was enabled at this launch. Packages are renamed only in <see cref="ApplyPending"/>, so the state recorded at construction is the launch state.</summary>
        readonly Dictionary<ModPackage, bool> launched = new Dictionary<ModPackage, bool>();

        /// <summary>Plugin DLL enable/disable changes cached while the page is open, relative to the next-launch state (<see cref="PluginFile.EnabledNext"/>); only differing entries are kept.</summary>
        readonly Dictionary<PluginFile, bool> pendingPlugins = new Dictionary<PluginFile, bool>();

        /// <summary>Reason of the last failed plugin DLL enable/disable.</summary>
        readonly Dictionary<PluginFile, string> pluginErrors = new Dictionary<PluginFile, string>();

        readonly List<ModRowViewModel> rows = new List<ModRowViewModel>();

        readonly List<PluginRowViewModel> pluginRows = new List<PluginRowViewModel>();

        /// <summary>Packages installed from zip this run, listed above the mod list. Read-only; the files are already in Mods, so they are not cleared when the page opens.</summary>
        readonly List<InstalledRowViewModel> installedRows = new List<InstalledRowViewModel>();

        /// <summary>Old packages replaced by a newer version installed from zip: read-only in the list, marked "Replaced", cannot be toggled.</summary>
        readonly HashSet<ModPackage> replaced = new HashSet<ModPackage>();

        /// <summary>Status line under the buttons (how many installed, failures, folder could not open, etc.); empty string hides it.</summary>
        string installStatus = "";

        string query = "";

        /// <summary>Number of rows matching the current query, for <see cref="SearchStatus"/>.</summary>
        int matchCount;

        /// <summary>The package list is registered by this launch's scan and its objects are stable (updated in place after renaming), so it is read only once here; the same goes for the plugin DLL list.</summary>
        public ModManagerViewModel()
        {
            foreach (ModPackage package in ModPackageRegistry.All)
            {
                rows.Add(new ModRowViewModel(this, package));
                launched[package] = package.Enabled;
            }

            foreach (PluginFile file in PluginFileRegistry.All)
            {
                pluginRows.Add(new PluginRowViewModel(this, file));
            }

            Toggle = new CuiCommand<ModRowViewModel>(Flip);
            TogglePlugin = new CuiCommand<PluginRowViewModel>(FlipPlugin);
            InstallZip = new CuiCommand(CLManagementUI.StartZipInstall);
            OpenModsFolder = new CuiCommand(OpenMods);
        }

        /// <summary>List rows, bound to the Items of ListBegin.</summary>
        public IReadOnlyList<ModRowViewModel> Rows => rows;

        /// <summary>Packages installed from zip, listed above the mod list.</summary>
        public IReadOnlyList<InstalledRowViewModel> InstalledRows => installedRows;

        /// <summary>BepInEx plugin DLL rows, bound to the Items of the plugin section's ListBegin.</summary>
        public IReadOnlyList<PluginRowViewModel> PluginRows => pluginRows;

        /// <summary>There are mod packages or plugin DLLs: only then is the search bar shown.</summary>
        public bool HasPackages => rows.Count != 0 || pluginRows.Count != 0;

        /// <summary>No mod packages (including those installed from zip this run): shows "None detected".</summary>
        public bool IsEmpty => rows.Count == 0 && installedRows.Count == 0;

        /// <summary>There are plugin DLLs: only then is the plugin section's description row shown.</summary>
        public bool HasPlugins => pluginRows.Count != 0;

        /// <summary>No plugin DLLs: shows "None detected".</summary>
        public bool HasNoPlugins => pluginRows.Count == 0;

        /// <summary>Shown only when the logo is available; otherwise CuiImage draws nothing but still reserves the row height, so the whole row is hidden.</summary>
        public bool HasLogo => CLBrandImages.Logo != null;

        /// <summary>Title and description of the "Install from zip..." button, fetched on each read so a language switch takes effect on the next read.</summary>
        public string InstallZipLabel => CLAPI.Localization.Text(ModManagerStrings.InstallZip);

        public string InstallZipDetail => CLAPI.Localization.Text(ModManagerStrings.InstallZipDetail);

        /// <summary>Title and description of the "Open Mods folder" button.</summary>
        public string OpenModsLabel => CLAPI.Localization.Text(ModManagerStrings.OpenMods);

        public string OpenModsDetail => CLAPI.Localization.Text(ModManagerStrings.OpenModsDetail);

        /// <summary>Status line under the buttons.</summary>
        public string InstallStatus => installStatus;

        /// <summary>The status line is shown only when it has text.</summary>
        public bool HasInstallStatus => installStatus.Length != 0;

        /// <summary>Query string of the search box (raw input). Setting it recomputes the visibility of each row.</summary>
        public string Query
        {
            get => query;
            set
            {
                string next = value ?? "";
                if (Set(ref query, next))
                {
                    ApplyFilter();
                }
            }
        }

        /// <summary>Text right of the search box: a hint when empty, otherwise the match count or "No matches" (same as <see cref="CLSearchRow"/>).</summary>
        public string SearchStatus
        {
            get
            {
                if (query.Length == 0)
                {
                    return CLAPI.Localization.Text(SearchStrings.HintMods);
                }

                if (matchCount == 0)
                {
                    return CLAPI.Localization.Text(SearchStrings.NoResult);
                }

                return string.Format(CLAPI.Localization.Text(SearchStrings.Result), matchCount);
            }
        }

        /// <summary>Number of pending changes (mod packages and plugin DLLs).</summary>
        public int PendingCount => pending.Count + pendingPlugins.Count;

        /// <summary>
        /// Number of packages whose desired state differs from this launch's state, which takes a restart: changes not yet on disk, plus those already renamed on an earlier OK
        /// (some renames failed in the confirm dialog and the player went back to the list; the successful ones still need a restart); plus packages installed from zip this run and plugin DLLs whose desired state differs.
        /// </summary>
        public int RestartCount
        {
            get
            {
                int count = installedRows.Count;
                foreach (ModRowViewModel row in rows)
                {
                    if (launched.TryGetValue(row.Package, out bool enabled) && TargetEnabled(row.Package) != enabled)
                    {
                        count++;
                    }
                }

                foreach (PluginRowViewModel row in pluginRows)
                {
                    if (TargetEnabled(row.File) != row.File.EnabledAtLaunch)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>There are pending changes: the reminder row at the bottom of the list is shown.</summary>
        public bool HasPending => PendingCount != 0;

        /// <summary>Reminder row at the bottom of the list. Built on each read, so a language switch takes effect on the next read.</summary>
        public string PendingNote => string.Format(CLAPI.Localization.Text(ModManagerStrings.PendingNote), PendingCount);

        /// <summary>Clicking a row flips its desired state (the parameter is the row).</summary>
        public CuiCommand<ModRowViewModel> Toggle { get; }

        /// <summary>Clicking a plugin DLL row flips its desired state (the parameter is the row).</summary>
        public CuiCommand<PluginRowViewModel> TogglePlugin { get; }

        /// <summary>"Install from zip..." button; the flow is in <see cref="CLManagementUI.StartZipInstall"/>.</summary>
        public CuiCommand InstallZip { get; }

        /// <summary>"Open Mods folder" button.</summary>
        public CuiCommand OpenModsFolder { get; }

        /// <summary>Number of packages installed from zip this run.</summary>
        internal int InstalledCount => installedRows.Count;

        /// <summary>The enabled state the player wants: the cached change if any, otherwise the package's current state.</summary>
        internal bool TargetEnabled(ModPackage package)
        {
            return pending.TryGetValue(package, out bool target) ? target : package.Enabled;
        }

        /// <summary>The enabled state the player wants for a plugin DLL: the cached change if any, otherwise the next-launch state.</summary>
        internal bool TargetEnabled(PluginFile file)
        {
            return pendingPlugins.TryGetValue(file, out bool target) ? target : file.EnabledNext;
        }

        /// <summary>Reason of the package's last failed enable/disable; null if none.</summary>
        internal string ErrorOf(ModPackage package)
        {
            return lastErrors.TryGetValue(package, out string error) ? error : null;
        }

        /// <summary>Reason of the plugin DLL's last failed enable/disable; null if none.</summary>
        internal string ErrorOf(PluginFile file)
        {
            return pluginErrors.TryGetValue(file, out string error) ? error : null;
        }

        /// <summary>This package has been replaced by a newer version installed from zip.</summary>
        internal bool IsReplaced(ModPackage package) => replaced.Contains(package);

        /// <summary>Sets the status line under the buttons; null counts as an empty string (hidden).</summary>
        internal void SetInstallStatus(string text)
        {
            installStatus = text ?? "";
            OnPropertyChanged(nameof(InstallStatus));
            OnPropertyChanged(nameof(HasInstallStatus));
        }

        /// <summary>
        /// After a zip install: previous installed entries with the same Id are removed and new ones added; old packages with the same Id in the mod list are marked replaced and their pending changes withdrawn.
        /// </summary>
        internal void AddInstalled(ZipInstallResult result)
        {
            foreach (ZipPackage package in result.Installed)
            {
                installedRows.RemoveAll(row => string.Equals(row.Package.Id, package.Id, StringComparison.OrdinalIgnoreCase));
                installedRows.Add(new InstalledRowViewModel(package, result));

                foreach (ModRowViewModel row in rows)
                {
                    if (string.Equals(row.Package.Id, package.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        replaced.Add(row.Package);
                        pending.Remove(row.Package);
                        lastErrors.Remove(row.Package);
                    }
                }
            }

            OnPropertyChanged(nameof(InstalledRows));
            OnPropertyChanged(nameof(IsEmpty));
            RefreshAll();
        }

        /// <summary>Called when the page opens or changes are discarded: clears cached changes, failure reasons, the status line and the search string. Packages installed this run and replaced marks are kept (the files are already in Mods).</summary>
        internal void Reset()
        {
            pending.Clear();
            lastErrors.Clear();
            pendingPlugins.Clear();
            pluginErrors.Clear();
            SetInstallStatus("");
            Query = "";
            RefreshAll();
        }

        /// <summary>
        /// Confirm dialog "OK": writes cached changes to disk one by one and plugin DLL changes into the request file; afterwards only failed entries remain cached. Returns whether everything was applied.
        /// </summary>
        internal bool ApplyPending()
        {
            // Package objects are stable within this launch, so apply from the cache directly without rescanning the disk.
            foreach (ModPackage package in new List<ModPackage>(pending.Keys))
            {
                bool target = pending[package];

                // The package was changed or deleted externally: keeping it cached would only make the confirm dialog pop up again and again, so log it and drop it.
                if (!File.Exists(package.SourcePath) && !Directory.Exists(package.SourcePath))
                {
                    lastErrors.Remove(package);
                    pending.Remove(package);
                    Plugin.Logger.LogWarning($"[CradleLoader] Mod package \"{package.Name}\" is no longer in the Mods folder; skipping its enable/disable change.");
                    continue;
                }

                if (ModPackageToggle.SetEnabled(package, target, out string error))
                {
                    lastErrors.Remove(package);
                    pending.Remove(package);
                }
                else
                {
                    // Failed renames stay in pending so the player can retry after returning to the list.
                    lastErrors[package] = error;
                }
            }

            if (pendingPlugins.Count != 0)
            {
                // Plugin DLL changes go into the request file all at once and succeed or fail together: on failure every entry records the reason and stays cached for a retry after returning to the list.
                if (PluginFileRegistry.Request(pendingPlugins, out string error))
                {
                    pendingPlugins.Clear();
                    pluginErrors.Clear();
                }
                else
                {
                    foreach (PluginFile file in pendingPlugins.Keys)
                    {
                        pluginErrors[file] = error;
                    }
                }
            }

            RefreshAll();
            return pending.Count == 0 && pendingPlugins.Count == 0;
        }

        /// <summary>Flips a row's desired state; flipping back to the package's current state withdraws the change from the cache. Replaced old packages are read-only and not flipped.</summary>
        void Flip(ModRowViewModel row)
        {
            if (replaced.Contains(row.Package))
            {
                return;
            }

            ModPackage package = row.Package;
            bool target = !TargetEnabled(package);
            if (target == package.Enabled)
            {
                pending.Remove(package);
            }
            else
            {
                pending[package] = target;
            }

            // The failure hint is only about the last operation; clear it after a new change.
            lastErrors.Remove(package);

            row.Refresh();
            RefreshPending();
        }

        /// <summary>Flips a plugin DLL's desired state; flipping back to the next-launch state withdraws the change from the cache.</summary>
        void FlipPlugin(PluginRowViewModel row)
        {
            PluginFile file = row.File;
            bool target = !TargetEnabled(file);
            if (target == file.EnabledNext)
            {
                pendingPlugins.Remove(file);
            }
            else
            {
                pendingPlugins[file] = target;
            }

            // The failure hint is only about the last operation; clear it after a new change.
            pluginErrors.Remove(file);

            row.Refresh();
            RefreshPending();
        }

        /// <summary>"Open Mods folder": opens it in Explorer; on failure the status line gives the reason.</summary>
        void OpenMods()
        {
            if (!FileDialog.OpenFolder(ModLayout.ModsDir, out string error))
            {
                SetInstallStatus(string.Format(CLAPI.Localization.Text(ModManagerStrings.StatusOpenFailed), error));
            }
        }

        /// <summary>Recomputes each row's visibility from the query string (without rebuilding the UI, which would interrupt the search box the player is typing in) and refreshes the status text. Packages installed this run are not filtered.</summary>
        void ApplyFilter()
        {
            string[] tokens = SearchQuery.Tokenize(query);
            int matched = 0;

            foreach (ModRowViewModel row in rows)
            {
                ModPackage package = row.Package;

                // Matches file name, Name, Id, author, description.
                bool hit = SearchQuery.MatchesAny(
                    tokens, Path.GetFileName(package.SourcePath),
                    package.Name, package.Id, package.Author, package.Description);

                if (hit)
                {
                    matched++;
                }

                row.IsVisible = hit;
            }

            foreach (PluginRowViewModel row in pluginRows)
            {
                PluginFile file = row.File;

                // Matches file name, display name, relative path, GUID.
                bool hit = SearchQuery.MatchesAny(
                    tokens, file.FileName, file.DisplayName, file.RelativePath,
                    string.Join(" ", file.Plugins.Select(p => p.Guid)));

                if (hit)
                {
                    matched++;
                }

                row.IsVisible = hit;
            }

            matchCount = matched;
            OnPropertyChanged(nameof(SearchStatus));
        }

        void RefreshAll()
        {
            foreach (ModRowViewModel row in rows)
            {
                row.Refresh();
            }

            foreach (PluginRowViewModel row in pluginRows)
            {
                row.Refresh();
            }

            foreach (InstalledRowViewModel row in installedRows)
            {
                row.Refresh();
            }

            RefreshPending();
        }

        void RefreshPending()
        {
            OnPropertyChanged(nameof(PendingCount));
            OnPropertyChanged(nameof(RestartCount));
            OnPropertyChanged(nameof(HasPending));
            OnPropertyChanged(nameof(PendingNote));
        }
    }

    /// <summary>A row of the mod list: title (checkbox, change mark, failure and not-loaded hints), detail popup body and color, search visibility.</summary>
    internal sealed class ModRowViewModel : CuiViewModel
    {
        // Truncation length of overlong fields. Description / Url come from what mod authors put in About.xml, with no length limit.
        const int HeadlineMax = 40;
        const int FieldMax = 46;
        const int DescriptionMax = 120;

        /// <summary>Red (RRGGBBAA) for the detail body when there is a load failure reason. Shared with the plugin DLL section.</summary>
        internal const string ErrorColorHex = "A82A20FF";

        readonly ModManagerViewModel owner;
        bool isVisible = true;

        internal ModRowViewModel(ModManagerViewModel owner, ModPackage package)
        {
            this.owner = owner;
            Package = package;
        }

        /// <summary>The mod package this row represents (by reference).</summary>
        internal ModPackage Package { get; }

        /// <summary>Button title: checkbox prefix, display name, <c>  *</c> when changed, failure and not-loaded hints. Replaced old packages are only marked "Replaced".</summary>
        public string Label
        {
            get
            {
                bool target = owner.TargetEnabled(Package);
                string prefix = target ? "[✓] " : "[ ] ";
                if (owner.IsReplaced(Package))
                {
                    return prefix + CLManagementUI.Headline(Package) + CLAPI.Localization.Text(ModManagerStrings.RowReplaced);
                }

                string dirtyMark = target != Package.Enabled ? "  *" : "";
                string failedMark = owner.ErrorOf(Package) != null ? CLAPI.Localization.Text(ModManagerStrings.RowFailed) : "";
                string problemMark = CLManagementUI.HasProblem(Package) ? CLAPI.Localization.Text(ModManagerStrings.RowProblem) : "";
                return prefix + CLManagementUI.Headline(Package) + dirtyMark + failedMark + problemMark;
            }
        }

        /// <summary>Body of the detail popup on hover, one entry per line.</summary>
        public string Detail => Compose();

        /// <summary>Color of the detail body: red when there is a failure reason, otherwise null (default color).</summary>
        public string DetailColor => owner.ErrorOf(Package) != null ? ErrorColorHex : null;

        /// <summary>Whether this row is shown after search filtering.</summary>
        public bool IsVisible
        {
            get => isVisible;
            set => Set(ref isVisible, value);
        }

        /// <summary>All properties of the row may have changed (null means all); bindings reread everything.</summary>
        internal void Refresh() => OnPropertyChanged(null);

        /// <summary>Builds the detail body, one entry per line; changes not yet on disk, failure reasons and not-loaded reasons are explained here.</summary>
        string Compose()
        {
            ModPackage package = Package;
            bool targetEnabled = owner.TargetEnabled(package);
            bool replacedNow = owner.IsReplaced(package);
            string error = owner.ErrorOf(package);
            var text = new StringBuilder();

            // Title matches the list row; the file name comes after the status line so it can be matched to the file on disk.
            text.Append(Clip(CLManagementUI.Headline(package), HeadlineMax));

            if (replacedNow)
            {
                text.Append('\n').Append(CLAPI.Localization.Text(ModManagerStrings.DetailReplaced));
            }

            if (package.Author != null)
            {
                text.Append('\n')
                    .Append(CLAPI.Localization.Text(ModManagerStrings.DetailAuthor))
                    .Append(Clip(package.Author, FieldMax));
            }

            if (package.Description != null)
            {
                text.Append('\n')
                    .Append(CLAPI.Localization.Text(ModManagerStrings.DetailDescription))
                    .Append(Clip(package.Description, DescriptionMax));
            }

            if (package.Url != null)
            {
                text.Append('\n')
                    .Append(CLAPI.Localization.Text(ModManagerStrings.DetailUrl))
                    .Append(Clip(package.Url, FieldMax));
            }

            // Replaced old packages no longer describe their enabled state, only where they went (see the line above).
            if (!replacedNow)
            {
                if (targetEnabled != package.Enabled)
                {
                    // Changed but not on disk: state the current state and the result after restart, so the player does not think one click takes effect.
                    text.Append('\n').Append(CLAPI.Localization.Text(package.Enabled
                        ? ModManagerStrings.DetailPendingDisable
                        : ModManagerStrings.DetailPendingEnable));
                }
                else if (!package.Enabled)
                {
                    // No pending change: the disk state is this launch's state, so no need to mention "takes effect after restart".
                    text.Append('\n').Append(CLAPI.Localization.Text(ModManagerStrings.DetailDisabled));
                }
            }

            // If not loaded, give the reason (invalid manifest, missing dependency, unsupported game version, unpack failure, etc.); also shown for disabled packages with a broken manifest, so the player sees it before enabling.
            // The reason is a full English sentence, truncated at the description length.
            if (package.Problem != null)
            {
                text.Append('\n')
                    .Append(CLAPI.Localization.Text(ModManagerStrings.DetailProblem))
                    .Append(Clip(package.Problem, DescriptionMax));
            }

            text.Append('\n').Append(Path.GetFileName(package.SourcePath));

            if (error != null)
            {
                text.Append('\n')
                    .Append(CLAPI.Localization.Text(ModManagerStrings.DetailFailed))
                    .Append(Clip(error, FieldMax));
            }

            return text.ToString();
        }

        /// <summary>Truncates overlong fields so long third-party text does not push later rows out. Shared by the mod list, the plugin DLL section and the zip-installed rows.</summary>
        internal static string Clip(string text, int max)
        {
            return text == null || text.Length <= max ? text : text.Substring(0, max - 1) + "…";
        }
    }

    /// <summary>A row of the BepInEx plugin DLL section: title (checkbox, change mark, failure and not-loaded hints), detail popup body and color, search visibility. The whole DLL is enabled or disabled together.</summary>
    internal sealed class PluginRowViewModel : CuiViewModel
    {
        const int HeadlineMax = 40;
        const int FieldMax = 46;
        const int DescriptionMax = 120;

        readonly ModManagerViewModel owner;
        bool isVisible = true;

        internal PluginRowViewModel(ModManagerViewModel owner, PluginFile file)
        {
            this.owner = owner;
            File = file;
        }

        /// <summary>The plugin DLL this row represents (by reference).</summary>
        internal PluginFile File { get; }

        /// <summary>Button title: checkbox prefix, display name, <c>  *</c> when changed, failure and not-loaded hints.</summary>
        public string Label
        {
            get
            {
                bool target = owner.TargetEnabled(File);
                string prefix = target ? "[✓] " : "[ ] ";
                string dirtyMark = target != File.EnabledAtLaunch ? "  *" : "";
                string failedMark = owner.ErrorOf(File) != null ? CLAPI.Localization.Text(ModManagerStrings.RowFailed) : "";
                string problemMark = HasProblem ? CLAPI.Localization.Text(ModManagerStrings.RowProblem) : "";
                return prefix + Headline + dirtyMark + failedMark + problemMark;
            }
        }

        /// <summary>Body of the detail popup on hover, one entry per line.</summary>
        public string Detail => Compose();

        /// <summary>Color of the detail body: red when there is a failure reason or disabling would stop plugins that depend on it, otherwise null (default color).</summary>
        public string DetailColor => owner.ErrorOf(File) != null || DependentsWarn ? ModRowViewModel.ErrorColorHex : null;

        /// <summary>Whether this row is shown after search filtering.</summary>
        public bool IsVisible
        {
            get => isVisible;
            set => Set(ref isVisible, value);
        }

        /// <summary>All properties of the row may have changed (null means all); bindings reread everything.</summary>
        internal void Refresh() => OnPropertyChanged(null);

        /// <summary>Title: display name; suffixed with <c>  v&lt;version&gt;</c> when there is a single plugin with a version.</summary>
        string Headline
        {
            get
            {
                string headline = File.DisplayName;
                if (File.Plugins.Count == 1 && !string.IsNullOrEmpty(File.Plugins[0].Version))
                {
                    headline += "  v" + File.Plugins[0].Version;
                }

                return headline;
            }
        }

        /// <summary>A plugin in the DLL has been loaded by BepInEx this run, and from this DLL (only accurate when asked after BepInEx finishes loading).</summary>
        bool Loaded => File.Plugins.Any(p => PluginFileRegistry.IsLoaded(p.Guid, File.RelativePath));

        /// <summary>A reason must be shown to the player: unreadable, or enabled but not loaded.</summary>
        bool HasProblem => File.Problem != null || (File.EnabledAtLaunch && File.Plugins.Count > 0 && !Loaded);

        /// <summary>Disabling it would also stop the plugins and mods that depend on it (the details use a warning sentence).</summary>
        bool DependentsWarn => !owner.TargetEnabled(File) && PluginFileRegistry.DependentsOf(File).Count != 0;

        /// <summary>Builds the detail body, one entry per line.</summary>
        string Compose()
        {
            bool targetEnabled = owner.TargetEnabled(File);
            string error = owner.ErrorOf(File);
            var text = new StringBuilder();

            text.Append(ModRowViewModel.Clip(Headline, HeadlineMax));

            string guids = string.Join(", ", File.Plugins.Select(p => p.Guid).Where(g => !string.IsNullOrEmpty(g)));
            if (guids.Length != 0)
            {
                text.Append('\n').Append(CLAPI.Localization.Text(ModManagerStrings.PluginDetailGuid)).Append(guids);
            }

            string path = "BepInEx\\plugins\\" + File.RelativePath.Replace('/', '\\') + (File.EnabledAtLaunch ? "" : ".disabled");
            text.Append('\n').Append(CLAPI.Localization.Text(ModManagerStrings.PluginDetailFile)).Append(path);

            if (targetEnabled != File.EnabledAtLaunch)
            {
                // Changed but not on disk: state the current state and the result after restart.
                text.Append('\n').Append(CLAPI.Localization.Text(File.EnabledAtLaunch
                    ? ModManagerStrings.DetailPendingDisable
                    : ModManagerStrings.DetailPendingEnable));
            }
            else if (!File.EnabledAtLaunch)
            {
                text.Append('\n').Append(CLAPI.Localization.Text(ModManagerStrings.DetailDisabled));
            }
            else
            {
                text.Append('\n').Append(CLAPI.Localization.Text(Loaded
                    ? ModManagerStrings.PluginDetailLoaded
                    : ModManagerStrings.PluginDetailNotLoaded));
            }

            List<string> dependents = PluginFileRegistry.DependentsOf(File);
            if (dependents.Count != 0)
            {
                string key = targetEnabled ? ModManagerStrings.PluginDetailDependents : ModManagerStrings.PluginDetailDependentsWarn;
                text.Append('\n').Append(string.Format(CLAPI.Localization.Text(key), string.Join(", ", dependents)));
            }

            if (File.Problem != null)
            {
                text.Append('\n')
                    .Append(CLAPI.Localization.Text(ModManagerStrings.DetailProblem))
                    .Append(ModRowViewModel.Clip(File.Problem, DescriptionMax));
            }

            if (error != null)
            {
                text.Append('\n')
                    .Append(CLAPI.Localization.Text(ModManagerStrings.DetailFailed))
                    .Append(ModRowViewModel.Clip(error, FieldMax));
            }

            return text.ToString();
        }
    }

    /// <summary>A package installed from zip, listed above the mod list: title (checkbox, version, new install or update note) and detail popup body. Read-only; takes effect per its state in Mods after restart.</summary>
    internal sealed class InstalledRowViewModel : CuiViewModel
    {
        const int HeadlineMax = 40;
        const int FieldMax = 46;
        const int DescriptionMax = 120;

        readonly ZipInstallResult result;

        internal InstalledRowViewModel(ZipPackage package, ZipInstallResult result)
        {
            Package = package;
            this.result = result;
        }

        /// <summary>The package this row represents (by reference).</summary>
        internal ZipPackage Package { get; }

        /// <summary>Button title: checkbox, name, version, and a new install, update, reinstall or downgrade note.</summary>
        public string Label
        {
            get
            {
                string action = Package.Action switch
                {
                    ZipPackageAction.New => CLAPI.Localization.Text(ModManagerStrings.InstalledNew),
                    ZipPackageAction.Update => string.Format(CLAPI.Localization.Text(ModManagerStrings.InstalledUpdate), Package.OldVersion),
                    ZipPackageAction.Reinstall => CLAPI.Localization.Text(ModManagerStrings.InstalledReinstall),
                    ZipPackageAction.Downgrade => string.Format(CLAPI.Localization.Text(ModManagerStrings.InstalledDowngrade), Package.OldVersion),
                    _ => throw new ArgumentOutOfRangeException(nameof(Package), Package.Action, null),
                };
                return "[✓] " + Package.Name + "  v" + Package.Version + action;
            }
        }

        /// <summary>Body of the detail popup on hover, one entry per line.</summary>
        public string Detail => Compose();

        /// <summary>All properties of the row may have changed (null means all); bindings reread everything.</summary>
        internal void Refresh() => OnPropertyChanged(null);

        string Compose()
        {
            var text = new StringBuilder();
            text.Append(ModRowViewModel.Clip(Package.Name + "  v" + Package.Version, HeadlineMax));

            if (!string.IsNullOrEmpty(Package.Author))
            {
                text.Append('\n')
                    .Append(CLAPI.Localization.Text(ModManagerStrings.DetailAuthor))
                    .Append(ModRowViewModel.Clip(Package.Author, FieldMax));
            }

            if (!string.IsNullOrEmpty(Package.Description))
            {
                text.Append('\n')
                    .Append(CLAPI.Localization.Text(ModManagerStrings.DetailDescription))
                    .Append(ModRowViewModel.Clip(Package.Description, DescriptionMax));
            }

            text.Append('\n').Append("Mods\\").Append(Package.TargetFileName);

            // Old packages deleted on install (those that could not be deleted are in NotRemoved and not counted).
            List<string> removed = Package.Replaces
                .Where(path => !result.NotRemoved.Any(n => string.Equals(n.Path, path, StringComparison.OrdinalIgnoreCase)))
                .Select(path => Path.GetFileName(path))
                .ToList();
            if (removed.Count != 0)
            {
                text.Append('\n').Append(CLAPI.Localization.Text(ModManagerStrings.DetailRemoved)).Append(string.Join(", ", removed));
            }

            if (Package.MissingDependencies.Count != 0)
            {
                text.Append('\n').Append(string.Format(CLAPI.Localization.Text(ModManagerStrings.InstallWarnMissing), string.Join(", ", Package.MissingDependencies)).Trim());
            }

            if (Package.ConflictsWithPlugin)
            {
                text.Append('\n').Append(CLAPI.Localization.Text(ModManagerStrings.InstallWarnConflict).Trim());
            }

            return text.ToString();
        }
    }
}
