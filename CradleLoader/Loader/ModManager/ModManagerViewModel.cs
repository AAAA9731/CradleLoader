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
    /// 模组管理页（<see cref="MODMANAGER"/>）的视图模型：模组包列表每行一个 <see cref="ModRowViewModel"/>，启停改动只缓存在这里，
    /// 玩家点"确定"并在确认窗里同意后才由 <see cref="ApplyPending"/> 改名落盘。BepInEx 插件 dll 一节每行一个 <see cref="PluginRowViewModel"/>，
    /// 从 zip 装好的包列在列表上面（<see cref="InstalledRowViewModel"/>）。页面的打开、确认流程在 <see cref="CLManagementUI"/>。
    /// </summary>
    internal sealed class ModManagerViewModel : CuiViewModel
    {
        /// <summary>本次打开页面期间缓存的启停改动，按模组包对象（引用相等）记；只记与包现状不同的项，<c>Count == 0</c> 即无待应用改动。</summary>
        readonly Dictionary<ModPackage, bool> pending = new Dictionary<ModPackage, bool>();

        /// <summary>上一次启停失败的原因，按模组包对象记。</summary>
        readonly Dictionary<ModPackage, string> lastErrors = new Dictionary<ModPackage, string>();

        /// <summary>本次启动时各包是否启用。包只在 <see cref="ApplyPending"/> 里改名，构造时记下的就是启动时的状态。</summary>
        readonly Dictionary<ModPackage, bool> launched = new Dictionary<ModPackage, bool>();

        /// <summary>本次打开页面期间缓存的插件 dll 启停改动，相对下次启动的状态（<see cref="PluginFile.EnabledNext"/>）；只记不同的项。</summary>
        readonly Dictionary<PluginFile, bool> pendingPlugins = new Dictionary<PluginFile, bool>();

        /// <summary>插件 dll 上一次启停失败的原因。</summary>
        readonly Dictionary<PluginFile, string> pluginErrors = new Dictionary<PluginFile, string>();

        readonly List<ModRowViewModel> rows = new List<ModRowViewModel>();

        readonly List<PluginRowViewModel> pluginRows = new List<PluginRowViewModel>();

        /// <summary>本次从 zip 装好的包，列在模组列表上面。只读，文件已经写进 Mods 了，打开页面时不清。</summary>
        readonly List<InstalledRowViewModel> installedRows = new List<InstalledRowViewModel>();

        /// <summary>被从 zip 装的新版本替换掉的旧包：列表里只读，标"已替换"，不能再启停。</summary>
        readonly HashSet<ModPackage> replaced = new HashSet<ModPackage>();

        /// <summary>按钮下面那行状态（装好了几个、失败、打不开文件夹等）；空串即不显示。</summary>
        string installStatus = "";

        string query = "";

        /// <summary>当前查询命中的行数，给 <see cref="SearchStatus"/> 用。</summary>
        int matchCount;

        /// <summary>包列表在本次启动扫描登记好且对象稳定（改名后就地更新），这里只读一次；插件 dll 列表同理。</summary>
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

        /// <summary>列表行，绑在 ListBegin 的 Items 上。</summary>
        public IReadOnlyList<ModRowViewModel> Rows => rows;

        /// <summary>从 zip 装好的包，列在模组列表上面。</summary>
        public IReadOnlyList<InstalledRowViewModel> InstalledRows => installedRows;

        /// <summary>BepInEx 插件 dll 的行，绑在插件一节的 ListBegin 的 Items 上。</summary>
        public IReadOnlyList<PluginRowViewModel> PluginRows => pluginRows;

        /// <summary>有模组包或插件 dll：搜索栏才显示。</summary>
        public bool HasPackages => rows.Count != 0 || pluginRows.Count != 0;

        /// <summary>没有模组包（含本次从 zip 装的）：显示"未检测到"。</summary>
        public bool IsEmpty => rows.Count == 0 && installedRows.Count == 0;

        /// <summary>有插件 dll：插件一节的说明行才显示。</summary>
        public bool HasPlugins => pluginRows.Count != 0;

        /// <summary>没有插件 dll：显示"未检测到"。</summary>
        public bool HasNoPlugins => pluginRows.Count == 0;

        /// <summary>logo 取得到才显示；取不到时 CuiImage 不画图，但那一行仍会留出高度，所以整个藏起来。</summary>
        public bool HasLogo => CLBrandImages.Logo != null;

        /// <summary>"从 zip 安装…"按钮的标题和说明，每次现取，切换语言后下次读取即生效。</summary>
        public string InstallZipLabel => CLAPI.Localization.Text(ModManagerStrings.InstallZip);

        public string InstallZipDetail => CLAPI.Localization.Text(ModManagerStrings.InstallZipDetail);

        /// <summary>"打开 Mods 文件夹"按钮的标题和说明。</summary>
        public string OpenModsLabel => CLAPI.Localization.Text(ModManagerStrings.OpenMods);

        public string OpenModsDetail => CLAPI.Localization.Text(ModManagerStrings.OpenModsDetail);

        /// <summary>按钮下面那行状态。</summary>
        public string InstallStatus => installStatus;

        /// <summary>状态行有文字才显示。</summary>
        public bool HasInstallStatus => installStatus.Length != 0;

        /// <summary>搜索框的查询串（原始输入）。设值即按它重算每行的显隐。</summary>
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

        /// <summary>搜索框右边的说明：没输入时是提示，有输入时是命中条数或"无匹配"（同 <see cref="CLSearchRow"/>）。</summary>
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

        /// <summary>待应用的改动条数（模组包和插件 dll）。</summary>
        public int PendingCount => pending.Count + pendingPlugins.Count;

        /// <summary>
        /// 期望状态和本次启动时不同的包数，要重启才生效：还没落盘的改动，加上之前确定时已经改好名的
        /// （确认框里部分改名失败、退回列表后，成功的那些仍要重启）；再加上本次从 zip 装好的包和期望状态不同的插件 dll。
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

        /// <summary>有待应用的改动：列表底部显示提醒行。</summary>
        public bool HasPending => PendingCount != 0;

        /// <summary>列表底部那行提醒。每次用时现拼，切换语言后下次读取即生效。</summary>
        public string PendingNote => string.Format(CLAPI.Localization.Text(ModManagerStrings.PendingNote), PendingCount);

        /// <summary>点击某一行：翻转它的期望状态（参数是这一行）。</summary>
        public CuiCommand<ModRowViewModel> Toggle { get; }

        /// <summary>点击插件 dll 的一行：翻转它的期望状态（参数是这一行）。</summary>
        public CuiCommand<PluginRowViewModel> TogglePlugin { get; }

        /// <summary>"从 zip 安装…"按钮，流程在 <see cref="CLManagementUI.StartZipInstall"/>。</summary>
        public CuiCommand InstallZip { get; }

        /// <summary>"打开 Mods 文件夹"按钮。</summary>
        public CuiCommand OpenModsFolder { get; }

        /// <summary>本次从 zip 装好的包数。</summary>
        internal int InstalledCount => installedRows.Count;

        /// <summary>玩家期望的启停状态：有缓存改动就用缓存值，否则就是包现状。</summary>
        internal bool TargetEnabled(ModPackage package)
        {
            return pending.TryGetValue(package, out bool target) ? target : package.Enabled;
        }

        /// <summary>插件 dll 玩家期望的启停状态：有缓存改动就用缓存值，否则就是下次启动的状态。</summary>
        internal bool TargetEnabled(PluginFile file)
        {
            return pendingPlugins.TryGetValue(file, out bool target) ? target : file.EnabledNext;
        }

        /// <summary>包上一次启停失败的原因；没有时为 null。</summary>
        internal string ErrorOf(ModPackage package)
        {
            return lastErrors.TryGetValue(package, out string error) ? error : null;
        }

        /// <summary>插件 dll 上一次启停失败的原因；没有时为 null。</summary>
        internal string ErrorOf(PluginFile file)
        {
            return pluginErrors.TryGetValue(file, out string error) ? error : null;
        }

        /// <summary>这个包已经被从 zip 装的新版本替换掉了。</summary>
        internal bool IsReplaced(ModPackage package) => replaced.Contains(package);

        /// <summary>设按钮下面那行状态；null 当空串（即不显示）。</summary>
        internal void SetInstallStatus(string text)
        {
            installStatus = text ?? "";
            OnPropertyChanged(nameof(InstallStatus));
            OnPropertyChanged(nameof(HasInstallStatus));
        }

        /// <summary>
        /// zip 装好之后：同 Id 的旧的本次装好项去掉，新的加进列表；模组列表里同 Id 的旧包标记为已替换，它的待应用改动一并撤销。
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

        /// <summary>打开页面或放弃改动时调用：清掉缓存的改动、失败原因、状态行和搜索串。本次装好的包和已替换标记不清（文件已经写进 Mods 了）。</summary>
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
        /// 确认窗"确定"：把缓存的改动逐条落到磁盘，插件 dll 的改动写进请求文件，之后缓存里只剩失败的项；返回是否全部应用完毕。
        /// </summary>
        internal bool ApplyPending()
        {
            // 包对象在本次启动内稳定，直接按缓存逐个落盘，不再重扫磁盘。
            foreach (ModPackage package in new List<ModPackage>(pending.Keys))
            {
                bool target = pending[package];

                // 包已被外部删改：留在缓存里只会让确认窗反复弹，记日志后直接丢掉。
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
                    // 改名失败的留在 pending 里，回到列表后玩家可以重试。
                    lastErrors[package] = error;
                }
            }

            if (pendingPlugins.Count != 0)
            {
                // 插件 dll 的改动整个写进请求文件，一次成败：失败的各项都记上原因，留在缓存里回到列表后可以重试。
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

        /// <summary>翻转一行的期望状态；翻回包现状时把这条改动从缓存里撤销掉。被替换的旧包只读，不翻。</summary>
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

            // 失败提示只针对上次的操作，重新改动后去掉。
            lastErrors.Remove(package);

            row.Refresh();
            RefreshPending();
        }

        /// <summary>翻转插件 dll 的期望状态；翻回下次启动的状态时把这条改动从缓存里撤销掉。</summary>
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

            // 失败提示只针对上次的操作，重新改动后去掉。
            pluginErrors.Remove(file);

            row.Refresh();
            RefreshPending();
        }

        /// <summary>"打开 Mods 文件夹"：在资源管理器里打开，失败时状态行说明原因。</summary>
        void OpenMods()
        {
            if (!FileDialog.OpenFolder(ModLayout.ModsDir, out string error))
            {
                SetInstallStatus(string.Format(CLAPI.Localization.Text(ModManagerStrings.StatusOpenFailed), error));
            }
        }

        /// <summary>按查询串重算每行的显隐（不重建界面，会打断玩家正在输入的搜索框），并刷新状态文字。本次装好的包不筛。</summary>
        void ApplyFilter()
        {
            string[] tokens = SearchQuery.Tokenize(query);
            int matched = 0;

            foreach (ModRowViewModel row in rows)
            {
                ModPackage package = row.Package;

                // 匹配文件名、Name、Id、作者、简介。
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

                // 匹配文件名、显示名、相对路径、GUID。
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

    /// <summary>模组列表的一行：标题（勾选、改动标记、失败与未加载提示）、详情浮窗的正文和颜色、搜索显隐。</summary>
    internal sealed class ModRowViewModel : CuiViewModel
    {
        // 超长字段截断长度。Description / Url 来自模组作者在 About.xml 里填的内容，没有任何长度约束。
        const int HeadlineMax = 40;
        const int FieldMax = 46;
        const int DescriptionMax = 120;

        /// <summary>有加载失败原因时详情正文用的红色（RRGGBBAA）。插件 dll 一节共用。</summary>
        internal const string ErrorColorHex = "A82A20FF";

        readonly ModManagerViewModel owner;
        bool isVisible = true;

        internal ModRowViewModel(ModManagerViewModel owner, ModPackage package)
        {
            this.owner = owner;
            Package = package;
        }

        /// <summary>这一行代表的模组包（按引用）。</summary>
        internal ModPackage Package { get; }

        /// <summary>按钮标题：勾选前缀、展示名、有改动的 <c>  *</c>、失败与未加载的提示。被替换的旧包只标"已替换"。</summary>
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

        /// <summary>悬停时详情浮窗的正文，一条一行。</summary>
        public string Detail => Compose();

        /// <summary>详情正文的颜色：有失败原因时用红色，否则为 null（用默认色）。</summary>
        public string DetailColor => owner.ErrorOf(Package) != null ? ErrorColorHex : null;

        /// <summary>搜索过滤后这一行是否显示。</summary>
        public bool IsVisible
        {
            get => isVisible;
            set => Set(ref isVisible, value);
        }

        /// <summary>整行所有属性都可能变了（null 表示全部），绑定会全部重读。</summary>
        internal void Refresh() => OnPropertyChanged(null);

        /// <summary>拼出详情正文，一条一行；已改动未落盘、失败原因、未加载原因都在这里说明。</summary>
        string Compose()
        {
            ModPackage package = Package;
            bool targetEnabled = owner.TargetEnabled(package);
            bool replacedNow = owner.IsReplaced(package);
            string error = owner.ErrorOf(package);
            var text = new StringBuilder();

            // 标题与列表行一致；文件名放在状态行之后，便于对上磁盘上的那个文件。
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

            // 被替换的旧包不再说明启停状态，只说明去向（见上面那行）。
            if (!replacedNow)
            {
                if (targetEnabled != package.Enabled)
                {
                    // 已改动但未落盘：需说清现状与重启后的结果，避免玩家以为点一下就生效。
                    text.Append('\n').Append(CLAPI.Localization.Text(package.Enabled
                        ? ModManagerStrings.DetailPendingDisable
                        : ModManagerStrings.DetailPendingEnable));
                }
                else if (!package.Enabled)
                {
                    // 无待应用改动，磁盘现状就是本次启动状态，不必再提"重启后生效"。
                    text.Append('\n').Append(CLAPI.Localization.Text(ModManagerStrings.DetailDisabled));
                }
            }

            // 没加载上就说明原因（清单有误、缺依赖、不支持当前游戏版本、解包失败等）；禁用的包清单坏了也要显示，玩家启用前就能看到。
            // 原因是整句英文，按简介的长度截断。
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

        /// <summary>截断超长字段，避免第三方长文本把后面的行挤没。模组列表、插件 dll 一节、从 zip 装的行共用。</summary>
        internal static string Clip(string text, int max)
        {
            return text == null || text.Length <= max ? text : text.Substring(0, max - 1) + "…";
        }
    }

    /// <summary>BepInEx 插件 dll 一节的一行：标题（勾选、改动标记、失败与未加载提示）、详情浮窗的正文和颜色、搜索显隐。整个 dll 一起启用或禁用。</summary>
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

        /// <summary>这一行代表的插件 dll（按引用）。</summary>
        internal PluginFile File { get; }

        /// <summary>按钮标题：勾选前缀、展示名、有改动的 <c>  *</c>、失败与未加载的提示。</summary>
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

        /// <summary>悬停时详情浮窗的正文，一条一行。</summary>
        public string Detail => Compose();

        /// <summary>详情正文的颜色：有失败原因或禁用会让依赖它的插件停掉时用红色，否则为 null（用默认色）。</summary>
        public string DetailColor => owner.ErrorOf(File) != null || DependentsWarn ? ModRowViewModel.ErrorColorHex : null;

        /// <summary>搜索过滤后这一行是否显示。</summary>
        public bool IsVisible
        {
            get => isVisible;
            set => Set(ref isVisible, value);
        }

        /// <summary>整行所有属性都可能变了（null 表示全部），绑定会全部重读。</summary>
        internal void Refresh() => OnPropertyChanged(null);

        /// <summary>标题：展示名；只有一个插件且写了版本号时后缀 <c>  v版本</c>。</summary>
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

        /// <summary>dll 里有插件这次已经由 BepInEx 加载、而且加载的就是这个 dll（BepInEx 加载完之后问才准）。</summary>
        bool Loaded => File.Plugins.Any(p => PluginFileRegistry.IsLoaded(p.Guid, File.RelativePath));

        /// <summary>要向玩家说明原因：读不出来，或者启用着却没加载上。</summary>
        bool HasProblem => File.Problem != null || (File.EnabledAtLaunch && File.Plugins.Count > 0 && !Loaded);

        /// <summary>要禁用它，依赖它的插件和模组也会停掉（详情里用警告句）。</summary>
        bool DependentsWarn => !owner.TargetEnabled(File) && PluginFileRegistry.DependentsOf(File).Count != 0;

        /// <summary>拼出详情正文，一条一行。</summary>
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
                // 已改动但未落盘：说清现状与重启后的结果。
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

    /// <summary>从 zip 装好的包，列在模组列表上面：标题（勾选、版本、新装或更新的说明）、详情浮窗的正文。只读，重启后按 Mods 里的状态生效。</summary>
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

        /// <summary>这一行代表的包（按引用）。</summary>
        internal ZipPackage Package { get; }

        /// <summary>按钮标题：勾选、名字、版本，以及新装、更新、重装或降级的说明。</summary>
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

        /// <summary>悬停时详情浮窗的正文，一条一行。</summary>
        public string Detail => Compose();

        /// <summary>整行所有属性都可能变了（null 表示全部），绑定会全部重读。</summary>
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

            // 装的时候删掉的旧包（删不掉的在 NotRemoved 里，不算）。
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
