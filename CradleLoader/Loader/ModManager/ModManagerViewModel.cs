using System.Collections.Generic;
using System.IO;
using System.Text;
using CradleLoader.Infra;
using CradleLoader.Loader.Packages;
using CradleLoader.Localization;
using CradleLoader.UI;

namespace CradleLoader.Loader
{
    /// <summary>
    /// 模组管理页（<see cref="MODMANAGER"/>）的视图模型：列表每行一个 <see cref="ModRowViewModel"/>，启停改动只缓存在这里，
    /// 玩家点"确定"并在确认窗里同意后才由 <see cref="ApplyPending"/> 改名落盘。页面的打开、确认流程在 <see cref="CLManagementUI"/>。
    /// </summary>
    internal sealed class ModManagerViewModel : CuiViewModel
    {
        /// <summary>本次打开页面期间缓存的启停改动，按模组包对象（引用相等）记；只记与包现状不同的项，<c>Count == 0</c> 即无待应用改动。</summary>
        readonly Dictionary<ModPackage, bool> pending = new Dictionary<ModPackage, bool>();

        /// <summary>上一次启停失败的原因，按模组包对象记。</summary>
        readonly Dictionary<ModPackage, string> lastErrors = new Dictionary<ModPackage, string>();

        /// <summary>本次启动时各包是否启用。包只在 <see cref="ApplyPending"/> 里改名，构造时记下的就是启动时的状态。</summary>
        readonly Dictionary<ModPackage, bool> launched = new Dictionary<ModPackage, bool>();

        readonly List<ModRowViewModel> rows = new List<ModRowViewModel>();

        string query = "";

        /// <summary>当前查询命中的行数，给 <see cref="SearchStatus"/> 用。</summary>
        int matchCount;

        /// <summary>包列表在本次启动扫描登记好且对象稳定（改名后就地更新），这里只读一次。</summary>
        public ModManagerViewModel()
        {
            foreach (ModPackage package in ModPackageRegistry.All)
            {
                rows.Add(new ModRowViewModel(this, package));
                launched[package] = package.Enabled;
            }

            Toggle = new CuiCommand<ModRowViewModel>(Flip);
        }

        /// <summary>列表行，绑在 ListBegin 的 Items 上。</summary>
        public IReadOnlyList<ModRowViewModel> Rows => rows;

        /// <summary>有模组包：搜索栏才显示。</summary>
        public bool HasPackages => rows.Count != 0;

        /// <summary>没有模组包：显示"未检测到"。</summary>
        public bool IsEmpty => rows.Count == 0;

        /// <summary>logo 取得到才显示；取不到时 CuiImage 不画图，但那一行仍会留出高度，所以整个藏起来。</summary>
        public bool HasLogo => CLBrandImages.Logo != null;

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

        /// <summary>待应用的改动条数。</summary>
        public int PendingCount => pending.Count;

        /// <summary>
        /// 期望状态和本次启动时不同的包数，要重启才生效：还没落盘的改动，加上之前确定时已经改好名的
        /// （确认框里部分改名失败、退回列表后，成功的那些仍要重启）。
        /// </summary>
        public int RestartCount
        {
            get
            {
                int count = 0;
                foreach (ModRowViewModel row in rows)
                {
                    if (launched.TryGetValue(row.Package, out bool enabled) && TargetEnabled(row.Package) != enabled)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>有待应用的改动：列表底部显示提醒行。</summary>
        public bool HasPending => pending.Count != 0;

        /// <summary>列表底部那行提醒。每次用时现拼，切换语言后下次读取即生效。</summary>
        public string PendingNote => string.Format(CLAPI.Localization.Text(ModManagerStrings.PendingNote), pending.Count);

        /// <summary>点击某一行：翻转它的期望状态（参数是这一行）。</summary>
        public CuiCommand<ModRowViewModel> Toggle { get; }

        /// <summary>玩家期望的启停状态：有缓存改动就用缓存值，否则就是包现状。</summary>
        internal bool TargetEnabled(ModPackage package)
        {
            return pending.TryGetValue(package, out bool target) ? target : package.Enabled;
        }

        /// <summary>包上一次启停失败的原因；没有时为 null。</summary>
        internal string ErrorOf(ModPackage package)
        {
            return lastErrors.TryGetValue(package, out string error) ? error : null;
        }

        /// <summary>打开页面或放弃改动时调用：清掉缓存的改动、失败原因和搜索串。</summary>
        internal void Reset()
        {
            pending.Clear();
            lastErrors.Clear();
            Query = "";
            RefreshAll();
        }

        /// <summary>
        /// 确认窗"确定"：把缓存的改动逐条落到磁盘，之后 pending 里只剩改名失败的项；返回是否全部应用完毕。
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

            RefreshAll();
            return pending.Count == 0;
        }

        /// <summary>翻转一行的期望状态；翻回包现状时把这条改动从缓存里撤销掉。</summary>
        void Flip(ModRowViewModel row)
        {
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

        /// <summary>按查询串重算每行的显隐（不重建界面，会打断玩家正在输入的搜索框），并刷新状态文字。</summary>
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

            matchCount = matched;
            OnPropertyChanged(nameof(SearchStatus));
        }

        void RefreshAll()
        {
            foreach (ModRowViewModel row in rows)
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

        /// <summary>有加载失败原因时详情正文用的红色（RRGGBBAA）。</summary>
        const string ErrorColorHex = "A82A20FF";

        readonly ModManagerViewModel owner;
        bool isVisible = true;

        internal ModRowViewModel(ModManagerViewModel owner, ModPackage package)
        {
            this.owner = owner;
            Package = package;
        }

        /// <summary>这一行代表的模组包（按引用）。</summary>
        internal ModPackage Package { get; }

        /// <summary>按钮标题：勾选前缀、展示名、有改动的 <c>  *</c>、失败与未加载的提示。</summary>
        public string Label
        {
            get
            {
                bool target = owner.TargetEnabled(Package);
                string prefix = target ? "[✓] " : "[ ] ";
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
            string error = owner.ErrorOf(package);
            var text = new StringBuilder();

            // 标题与列表行一致；文件名放在状态行之后，便于对上磁盘上的那个文件。
            text.Append(Clip(CLManagementUI.Headline(package), HeadlineMax));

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

        /// <summary>截断超长字段，避免第三方长文本把后面的行挤没。</summary>
        static string Clip(string text, int max)
        {
            return text == null || text.Length <= max ? text : text.Substring(0, max - 1) + "…";
        }
    }
}
