using System;
using System.Collections.Generic;
using nel;
using CradleLoader.Utils;
using XX;

namespace CradleLoader.Settings
{
    /// <summary>
    /// 设置界面的搜索过滤：按分类页（<see cref="Designer"/>）分别登记可搜索的条目，按查询串把不匹配的块收起来
    /// （置 <c>DsnMem.active = false</c>，靠原版行管理器的重排机制不占位，不重建界面）。
    /// 0.30 起原版设置项与页内按钮一并过滤、未命中的块（含分隔线）一律收起，整页没有命中时由 <c>SettingsTabs</c> 禁用该页签；
    /// 0.29 只有一个主设置页，只过滤 CradleLoader 注册的设置项，原版行原样保留。全局单例，同一时刻只有一个设置界面立着。
    /// </summary>
    internal static class SettingsSearchFilter
    {
        /// <summary>一个设置项在界面上占用的那几个块（标签、控件本体、值显示区……）。</summary>
        internal sealed class RowRecorder
        {
            readonly TabRecorder owner;

            internal RowRecorder(TabRecorder owner, SettingDefinition setting)
            {
                this.owner = owner;
                Setting = setting;
            }

            internal SettingDefinition Setting { get; }

            internal List<DesignerRowMem.DsnMem> Blocks { get; } = [];

            /// <summary>登记一个块。传 null 是允许的（渲染分支没画出这个块），直接忽略。</summary>
            internal void Add(IDesignerBlock block) => owner.Remember(Blocks, block);
        }

        /// <summary>一个分区：分隔线 + 标题这两个"头部块"，加上它下面的所有设置行。</summary>
        internal sealed class GroupRecorder
        {
            readonly TabRecorder owner;

            internal GroupRecorder(TabRecorder owner, SettingGroup group)
            {
                this.owner = owner;
                Group = group;
            }

            internal SettingGroup Group { get; }

            internal List<DesignerRowMem.DsnMem> Header { get; } = [];

            internal List<RowRecorder> Rows { get; } = [];

            internal void AddHeader(IDesignerBlock block) => owner.Remember(Header, block);

            internal RowRecorder OpenRow(SettingDefinition setting)
            {
                var row = new RowRecorder(owner, setting);
                Rows.Add(row);
                return row;
            }
        }

        /// <summary>CradleLoader 分区以外的可搜索条目：原版设置项，或页内的原版按钮（按键设置、重置……）。</summary>
        internal sealed class ItemRecorder
        {
            internal ItemRecorder(bool isSetting, string[] haystacks)
            {
                IsSetting = isSetting;
                Haystacks = haystacks;
            }

            /// <summary>是否计入命中条数；页内按钮不算设置项，但命中时同样让整页保持可用。</summary>
            internal bool IsSetting { get; }

            /// <summary>任一串单独满足全部条件即命中，见 <see cref="SearchQuery.MatchesAny"/>。</summary>
            internal string[] Haystacks { get; }

            internal List<DesignerRowMem.DsnMem> Blocks { get; } = [];
        }

        /// <summary>一个分类页（0.29 只有主设置页这一个）。</summary>
        internal sealed class TabRecorder
        {
            internal TabRecorder(Designer tab, string key)
            {
                Tab = tab;
                Key = key;
                Rows = tab?.getRowManager();
            }

            /// <summary>持有这些块的 designer，重排要对它调。</summary>
            internal Designer Tab { get; }

            /// <summary>分类页签的 key（原版枚举名或自定义分类 Id）；0.29 为 null。</summary>
            internal string Key { get; }

            /// <summary>
            /// 这一页的行管理器，登记时取出 <c>DsnMem</c> 存好，不事后现查——游戏内切换菜单分类时外层那张表会被清空，页自己的行管理器则安全。
            /// </summary>
            internal DesignerRowMem Rows { get; }

            internal List<GroupRecorder> Groups { get; } = [];

            internal List<ItemRecorder> Items { get; } = [];

            /// <summary>
            /// 登记完成时整页每个块原本的显隐。非 null 表示过滤接管整页：查询中只有命中条目的块显示，其余（分隔线、未登记的块）一律收起，
            /// 查询清空时按这张表还原；null 时只动登记过的块（0.29 的行为）。
            /// </summary>
            internal Dictionary<DesignerRowMem.DsnMem, bool> Baseline { get; private set; }

            /// <summary>最近一次过滤后这一页是否还有命中；没有查询时恒为 true。</summary>
            internal bool Matched { get; set; } = true;

            internal void Remember(List<DesignerRowMem.DsnMem> into, IDesignerBlock block)
            {
                if (block == null || Rows == null)
                {
                    return;
                }

                DesignerRowMem.DsnMem mem = Rows.getBlockMemory(block);
                if (mem != null)
                {
                    into.Add(mem);
                }
            }

            internal GroupRecorder OpenGroup(SettingGroup group)
            {
                var recorder = new GroupRecorder(this, group);
                Groups.Add(recorder);
                return recorder;
            }

            internal ItemRecorder AddItem(bool isSetting, params string[] haystacks)
            {
                var item = new ItemRecorder(isSetting, haystacks);
                Items.Add(item);
                return item;
            }

#if AIC_030_OR_GREATER
            /// <summary>这一页登记完毕后调用：记下整页块的原始显隐，从此过滤接管整页。</summary>
            internal void TakeOverWholeTab()
            {
                if (Rows == null)
                {
                    return;
                }

                Baseline = new Dictionary<DesignerRowMem.DsnMem, bool>();
                int count = Rows.block_count;
                for (int i = 0; i < count; i++)
                {
                    DesignerRowMem.DsnMem mem = Rows.getBlockMemoryByIndex(i);
                    if (mem != null)
                    {
                        Baseline[mem] = mem.active;
                    }
                }
            }
#endif
        }

        static readonly List<TabRecorder> tabs = [];
        static string query = "";

        internal static IReadOnlyList<TabRecorder> Tabs => tabs;

        /// <summary>当前查询命中的设置项条数，供搜索栏右侧的状态文字用。</summary>
        internal static int MatchCount { get; private set; }

        /// <summary>当前是否有生效的查询。</summary>
        internal static bool HasQuery => SearchQuery.Tokenize(query).Length > 0;

        /// <summary>取某一页的登记表，没有就新建。</summary>
        internal static TabRecorder OpenTab(Designer tab, string key)
        {
            foreach (TabRecorder existing in tabs)
            {
                if (ReferenceEquals(existing.Tab, tab))
                {
                    return existing;
                }
            }

            var recorder = new TabRecorder(tab, key);
            tabs.Add(recorder);
            return recorder;
        }

        /// <summary>
        /// 丢掉登记表与查询词：新的设置界面开始构造时、旧界面拆掉时都调。不在此恢复可见性，撤销过滤是搜索栏自己的事（<see cref="CLSearchRow.Reset"/>）。
        /// </summary>
        internal static void Clear()
        {
            tabs.Clear();
            query = "";
            MatchCount = 0;
        }

        /// <summary>按查询串重算所有页的显隐并重排（空串 = 全部还原）。</summary>
        internal static void Apply(string newQuery)
        {
            query = newQuery ?? "";
            Refresh();
        }

        /// <summary>按当前查询重算一遍；新的一页登记完、或查询变化时调用。</summary>
        internal static void Refresh()
        {
            string[] tokens = SearchQuery.Tokenize(query);
            int matched = 0;
            foreach (TabRecorder tab in tabs)
            {
                try
                {
                    ApplyTab(tab, tokens, ref matched);
                }
                catch (Exception e)
                {
                    // 过滤画崩不能带垮整个设置界面；最坏情况是停在半过滤状态，清空搜索框可恢复。
                    CLAPI.Errors.Report(e, "filtering the settings screen");
                    Plugin.Logger.LogError($"[CradleLoader.Settings] Failed to apply the search filter \"{query}\" to tab {tab.Key ?? "main"}.");
                }
            }

            MatchCount = matched;

#if AIC_030_OR_GREATER
            SettingsTabs.OnFiltered(tokens.Length > 0);
#endif
        }

        /// <summary>
        /// 过滤一页。分区标题命中时该分区全显；分区头部仅在留有可见行时显示。
        /// </summary>
        static void ApplyTab(TabRecorder tab, string[] tokens, ref int matched)
        {
            // Unity 的假 null：页可能已随界面销毁。
            if (tab.Tab == null || tab.Rows == null)
            {
                return;
            }

            bool querying = tokens.Length > 0;
            HashSet<DesignerRowMem.DsnMem> shown = tab.Baseline != null ? new HashSet<DesignerRowMem.DsnMem>() : null;
            bool any = false;

            foreach (ItemRecorder item in tab.Items)
            {
                bool hit = SearchQuery.MatchesAny(tokens, item.Haystacks);
                if (hit)
                {
                    any = true;
                    if (item.IsSetting)
                    {
                        matched++;
                    }
                }

                Show(item.Blocks, hit, shown);
            }

            foreach (GroupRecorder group in tab.Groups)
            {
                bool groupHit = SearchQuery.Matches(group.Group.DisplayTitle, tokens);
                bool anyRow = false;
                foreach (RowRecorder row in group.Rows)
                {
                    bool hit = groupHit || SearchQuery.MatchesAny(
                        tokens, row.Setting.DisplayLabel, row.Setting.DisplayDescription);
                    anyRow |= hit;
                    if (hit)
                    {
                        matched++;
                    }

                    Show(row.Blocks, hit, shown);
                }

                Show(group.Header, anyRow, shown);
                any |= anyRow;
            }

            if (shown != null)
            {
                foreach (KeyValuePair<DesignerRowMem.DsnMem, bool> pair in tab.Baseline)
                {
                    CLSearchRow.SetVisible(pair.Key, pair.Value && (!querying || shown.Contains(pair.Key)));
                }
            }

            tab.Matched = !querying || any;

            // force：块尺寸未变，row_remake_flag 不会自动立起，须强制重排才能反映可见性变化。
            tab.Tab.rowRemakeCheck(force: true);
        }

        /// <summary>接管整页时只收集"该显示"的块，最后按基线统一落实；否则直接设登记过的块。</summary>
        static void Show(List<DesignerRowMem.DsnMem> blocks, bool visible, HashSet<DesignerRowMem.DsnMem> shown)
        {
            if (shown != null)
            {
                if (visible)
                {
                    foreach (DesignerRowMem.DsnMem block in blocks)
                    {
                        shown.Add(block);
                    }
                }

                return;
            }

            foreach (DesignerRowMem.DsnMem block in blocks)
            {
                CLSearchRow.SetVisible(block, visible);
            }
        }
    }
}
