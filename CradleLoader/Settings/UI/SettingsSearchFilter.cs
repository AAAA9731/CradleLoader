using System;
using System.Collections.Generic;
using UnityEngine;
using XX;
using CradleLoader.Infra;

namespace CradleLoader.Settings.UI
{
    /// <summary>
    /// 设置界面的搜索过滤：按页（<see cref="Designer"/>）分别登记可搜索的条目，有查询时把不匹配的条目划去（样子见 <see cref="Strikeable"/>），
    /// 不收起任何行，界面不重排，玩家看得到哪些被划掉了。登记的页有两种：原版分类页（整页没有命中时由 <c>SettingsTabs</c> 锁定该页签），
    /// 和模组设置页里每个模组的右侧面板（没有命中时由 <see cref="ModSettingsPage"/> 把左侧列表里的模组名灰掉）。
    /// 0.30 起原版设置项与页内按钮一并参与；0.29 只有一个主设置页，原版那边只过滤"模组设置"按钮。全局单例，同一时刻只有一个设置界面立着。
    /// </summary>
    internal static class SettingsSearchFilter
    {
        /// <summary>原版设置项禁用时的标签色（<c>CfgEntry.enabled = false</c>）。</summary>
        const uint DisabledTextColor = 4288057994u;

        /// <summary>
        /// 界面上可以划去的一处：设置项的标签和控件、分区标题、页内按钮，标签与控件任一可缺。
        /// 划去照搬原版禁用设置项的样子（标题画面里的"难度"就是）：标签换成禁用色，控件锁定——数值条变灰、数值变淡，
        /// 光标停上去时数值上画一道横线，按钮换成锁定的底色。锁定的控件改不了值、点不动，但和页签一样不从导航里摘掉，光标照样能停上去看说明。
        /// 原版自己锁着的控件不碰，恢复时也不会被解开。
        /// </summary>
        internal sealed class Strikeable
        {
            readonly FillBlock label;
            readonly aBtn control;
            bool struck;
            Color32 labelColor;
            bool lockedBefore;
            bool clickWhileLocked;

            internal Strikeable(FillBlock label, aBtn control)
            {
                this.label = label;
                this.control = control;
            }

            /// <summary>划去或恢复；状态没变时不碰界面。</summary>
            internal void Set(bool strike)
            {
                if (strike == struck)
                {
                    return;
                }

                struck = strike;

                // Unity 的假 null：标签和控件可能已随界面销毁。
                if (label != null)
                {
                    if (strike)
                    {
                        labelColor = label.TxCol;
                    }

                    label.TxCol = strike ? C32.d2c(DisabledTextColor) : labelColor;
                }

                if (control == null)
                {
                    return;
                }

                if (strike)
                {
                    lockedBefore = control.isLocked();
                }

                if (lockedBefore)
                {
                    return;
                }

                // 设计器建的控件默认 locked_click = true：锁着照样执行点击（按钮照开）。原版 setMeterEnable 锁之前也先关掉它；恢复时还原。
                if (strike)
                {
                    clickWhileLocked = control.locked_click;
                }

                control.locked_click = strike ? false : clickWhileLocked;
                control.SetLocked(strike, fine_flag: true, no_change_binding: true);
                // 数值的透明度只在数值区激活、退出时才按锁定状态重算，原版 setMeterEnable 改锁定后也补了这一句。
                (control as aBtnMeter)?.getCtSetter()?.fineAlpha();
            }
        }

        /// <summary>一个 CradleLoader 设置项。</summary>
        internal sealed class RowRecorder
        {
            internal RowRecorder(SettingDefinition setting)
            {
                Setting = setting;
            }

            internal SettingDefinition Setting { get; }

            /// <summary>这一行的标签与控件，不匹配时划去；一样都没画出来时为 null。</summary>
            internal Strikeable View { get; set; }
        }

        /// <summary>一个分区：标题，加上它下面的所有设置行。</summary>
        internal sealed class GroupRecorder
        {
            internal GroupRecorder(SettingGroup group)
            {
                Group = group;
            }

            internal SettingGroup Group { get; }

            /// <summary>分区标题；分区里一行都不匹配（且标题本身也不匹配）时划去。</summary>
            internal Strikeable Title { get; set; }

            internal List<RowRecorder> Rows { get; } = [];

            internal RowRecorder OpenRow(SettingDefinition setting)
            {
                var row = new RowRecorder(setting);
                Rows.Add(row);
                return row;
            }
        }

        /// <summary>CradleLoader 分区以外的可搜索条目：原版设置项，或页内的原版按钮（按键设置、重置……）。</summary>
        internal sealed class ItemRecorder
        {
            internal ItemRecorder(bool isSetting, string[] haystacks, Func<string[], bool> matcher = null)
            {
                IsSetting = isSetting;
                Haystacks = haystacks;
                Matcher = matcher;
            }

            /// <summary>是否计入命中条数；页内按钮不算设置项，但命中时同样让整页保持可用。</summary>
            internal bool IsSetting { get; }

            /// <summary>任一串单独满足全部条件即命中，见 <see cref="SearchQuery.MatchesAny"/>。</summary>
            internal string[] Haystacks { get; }

            /// <summary>额外的命中条件（收切好的词），与 <see cref="Haystacks"/> 任一满足即命中；"模组设置"按钮靠它跟着模组设置项的命中走。</summary>
            internal Func<string[], bool> Matcher { get; }

            /// <summary>不匹配时划去的界面；找不到时为 null（照样参与计数与页签锁定）。</summary>
            internal Strikeable View { get; set; }
        }

        /// <summary>一页：原版分类页（0.29 只有主设置页这一个），或模组设置页里一个模组的面板。</summary>
        internal sealed class TabRecorder
        {
            internal TabRecorder(Designer tab, string key)
            {
                Tab = tab;
                Key = key;
            }

            internal Designer Tab { get; }

            /// <summary>原版分类页签的 key（枚举名），0.29 的主设置页为 null；模组面板以 <c>mods/</c> 开头，没有对应的页签。</summary>
            internal string Key { get; }

            /// <summary>整页的标题（模组面板 = 模组名）；命中时页内所有分区都算命中。原版分类页为 null。</summary>
            internal string Title { get; set; }

            internal List<GroupRecorder> Groups { get; } = [];

            internal List<ItemRecorder> Items { get; } = [];

            /// <summary>最近一次过滤后这一页是否还有命中；没有查询时恒为 true。</summary>
            internal bool Matched { get; set; } = true;

            internal GroupRecorder OpenGroup(SettingGroup group)
            {
                var recorder = new GroupRecorder(group);
                Groups.Add(recorder);
                return recorder;
            }

            internal ItemRecorder AddItem(bool isSetting, params string[] haystacks)
            {
                var item = new ItemRecorder(isSetting, haystacks);
                Items.Add(item);
                return item;
            }

            internal ItemRecorder AddItem(Func<string[], bool> matcher, params string[] haystacks)
            {
                var item = new ItemRecorder(false, haystacks, matcher);
                Items.Add(item);
                return item;
            }
        }

        static readonly List<TabRecorder> tabs = [];
        static string query = "";

        internal static IReadOnlyList<TabRecorder> Tabs => tabs;

        /// <summary>当前查询命中的设置项条数，供搜索栏右侧的状态文字用。</summary>
        internal static int MatchCount { get; private set; }

        /// <summary>当前是否有生效的查询。</summary>
        internal static bool HasQuery => SearchQuery.Tokenize(query).Length > 0;

        /// <summary>登记一处可划去的界面（见 <see cref="Strikeable"/>）；标签与控件都为 null 时返回 null。</summary>
        internal static Strikeable Strike(FillBlock label, aBtn control = null)
        {
            return label == null && control == null ? null : new Strikeable(label, control);
        }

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
        /// 丢掉登记表与查询词：新的设置界面开始构造时、旧界面拆掉时都调。不在此恢复被划去的条目，撤销过滤是搜索栏自己的事（<see cref="CLSearchRow.Reset"/>）。
        /// </summary>
        internal static void Clear()
        {
            tabs.Clear();
            query = "";
            MatchCount = 0;
        }

        /// <summary>按查询串重新划一遍（空串 = 全部恢复）。</summary>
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

            ModSettingsPage.OnFiltered(tokens.Length > 0);
#if AIC_030_OR_GREATER
            SettingsTabs.OnFiltered(tokens.Length > 0);
#endif
        }

        /// <summary>一个分区在查询下有没有命中：<paramref name="title"/>（所在页的标题，可为 null）、分区标题、任一行的标签或说明。与 <see cref="ApplyTab"/> 判定一致。</summary>
        internal static bool Matches(SettingGroup group, string title, string[] tokens)
        {
            if (tokens.Length == 0 || (title != null && SearchQuery.Matches(title, tokens))
                || SearchQuery.Matches(group.DisplayTitle, tokens))
            {
                return true;
            }

            foreach (SettingDefinition setting in group.Settings)
            {
                if (SearchQuery.MatchesAny(tokens, setting.DisplayLabel, setting.DisplayDescription))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>过滤一页。页标题或分区标题命中时该分区所有行都算命中；分区里一行都没命中时连标题一起划去。</summary>
        static void ApplyTab(TabRecorder tab, string[] tokens, ref int matched)
        {
            // Unity 的假 null：页可能已随界面销毁。
            if (tab.Tab == null)
            {
                return;
            }

            bool querying = tokens.Length > 0;
            bool any = false;

            foreach (ItemRecorder item in tab.Items)
            {
                bool hit = !querying || SearchQuery.MatchesAny(tokens, item.Haystacks)
                    || (item.Matcher?.Invoke(tokens) ?? false);
                if (hit)
                {
                    any = true;
                    if (item.IsSetting && querying)
                    {
                        matched++;
                    }
                }

                item.View?.Set(!hit);
            }

            bool titleHit = querying && tab.Title != null && SearchQuery.Matches(tab.Title, tokens);
            foreach (GroupRecorder group in tab.Groups)
            {
                bool groupHit = !querying || titleHit || SearchQuery.Matches(group.Group.DisplayTitle, tokens);
                bool anyRow = false;
                foreach (RowRecorder row in group.Rows)
                {
                    bool hit = groupHit || SearchQuery.MatchesAny(
                        tokens, row.Setting.DisplayLabel, row.Setting.DisplayDescription);
                    anyRow |= hit;
                    if (hit && querying)
                    {
                        matched++;
                    }

                    row.View?.Set(!hit);
                }

                group.Title?.Set(!groupHit && !anyRow);
                any |= anyRow;
            }

            tab.Matched = !querying || any;
        }
    }
}
