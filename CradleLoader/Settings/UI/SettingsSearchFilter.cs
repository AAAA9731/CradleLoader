using System;
using System.Collections.Generic;
using UnityEngine;
using XX;
using CradleLoader.Infra;

namespace CradleLoader.Settings.UI
{
    /// <summary>
    /// Search filtering for the settings screen: searchable items are recorded per page (<see cref="Designer"/>), and with a query, non-matching items are struck through (appearance in <see cref="Strikeable"/>);
    /// no rows collapse and the screen does not relayout, so the player can see what was struck. There are two kinds of recorded page: the game's category pages (<c>SettingsTabs</c> locks the tab when the whole page has no match)
    /// and each mod's right-hand panel on the mod settings page (<see cref="ModSettingsPage"/> grays out the mod name in the list on the left when it has no match).
    /// From 0.30 the game's settings and in-page buttons take part too; 0.29 has only one main settings page, where only the "Mod Settings" button is filtered on the game side. A global singleton; only one settings screen stands at a time.
    /// </summary>
    internal static class SettingsSearchFilter
    {
        /// <summary>Label color of a disabled game setting (<c>CfgEntry.enabled = false</c>).</summary>
        const uint DisabledTextColor = 4288057994u;

        /// <summary>
        /// One place on screen that can be struck through: a setting's label and control, a section title, or an in-page button; either the label or the control may be missing.
        /// Striking copies the look of the game's disabled settings (like "Difficulty" on the title screen): the label takes the disabled color and the control is locked, so the meter grays out, the value fades,
        /// a line is drawn through the value when the cursor rests on it, and buttons take the locked background. Locked controls cannot change value or be clicked, but like tabs they stay in navigation, so the cursor can still rest on them to read the description.
        /// Controls the game locked itself are left alone and are not unlocked on restore.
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

            /// <summary>Strikes through or restores; does not touch the screen when the state is unchanged.</summary>
            internal void Set(bool strike)
            {
                if (strike == struck)
                {
                    return;
                }

                struck = strike;

                // Unity's fake null: the label and control may have been destroyed with the screen.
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

                // Controls built by the designer default to locked_click = true, which still runs clicks while locked (buttons still open). The game's setMeterEnable also turns it off before locking; it is restored on unstrike.
                if (strike)
                {
                    clickWhileLocked = control.locked_click;
                }

                control.locked_click = strike ? false : clickWhileLocked;
                control.SetLocked(strike, fine_flag: true, no_change_binding: true);
                // The value's alpha is recomputed from the locked state only when the value area activates or exits; the game's setMeterEnable also adds this call after changing the lock.
                (control as aBtnMeter)?.getCtSetter()?.fineAlpha();
            }
        }

        /// <summary>One CradleLoader setting.</summary>
        internal sealed class RowRecorder
        {
            internal RowRecorder(SettingDefinition setting)
            {
                Setting = setting;
            }

            internal SettingDefinition Setting { get; }

            /// <summary>The row's label and control, struck through when not matching; null if neither was drawn.</summary>
            internal Strikeable View { get; set; }
        }

        /// <summary>A section: the title plus all setting rows under it.</summary>
        internal sealed class GroupRecorder
        {
            internal GroupRecorder(SettingGroup group)
            {
                Group = group;
            }

            internal SettingGroup Group { get; }

            /// <summary>The section title; struck through when no row in the section matches (and the title itself does not match).</summary>
            internal Strikeable Title { get; set; }

            internal List<RowRecorder> Rows { get; } = [];

            internal RowRecorder OpenRow(SettingDefinition setting)
            {
                var row = new RowRecorder(setting);
                Rows.Add(row);
                return row;
            }
        }

        /// <summary>A searchable item outside CradleLoader sections: a game setting, or a game button in the page (Key Config, Reset...).</summary>
        internal sealed class ItemRecorder
        {
            internal ItemRecorder(bool isSetting, string[] haystacks, Func<string[], bool> matcher = null)
            {
                IsSetting = isSetting;
                Haystacks = haystacks;
                Matcher = matcher;
            }

            /// <summary>Whether it counts toward the match count; in-page buttons are not settings, but a match keeps the page usable all the same.</summary>
            internal bool IsSetting { get; }

            /// <summary>It matches when any single string satisfies all conditions; see <see cref="SearchQuery.MatchesAny"/>.</summary>
            internal string[] Haystacks { get; }

            /// <summary>Extra match condition (taking the split tokens); matching it or any of <see cref="Haystacks"/> counts as a match. The "Mod Settings" button uses it to follow matches among mod settings.</summary>
            internal Func<string[], bool> Matcher { get; }

            /// <summary>The UI struck through when not matching; null if not found (it still counts and still affects tab locking).</summary>
            internal Strikeable View { get; set; }
        }

        /// <summary>One page: a game category page (0.29 only has the main settings page), or one mod's panel on the mod settings page.</summary>
        internal sealed class TabRecorder
        {
            internal TabRecorder(Designer tab, string key)
            {
                Tab = tab;
                Key = key;
            }

            internal Designer Tab { get; }

            /// <summary>The key (enum name) of the game category tab; null for the 0.29 main settings page; mod panels start with <c>mods/</c> and have no tab.</summary>
            internal string Key { get; }

            /// <summary>The whole page's title (mod panel = mod name); when it matches, every section in the page counts as matching. null for the game's category pages.</summary>
            internal string Title { get; set; }

            internal List<GroupRecorder> Groups { get; } = [];

            internal List<ItemRecorder> Items { get; } = [];

            /// <summary>Whether this page still had matches after the latest filtering; always true with no query.</summary>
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

        /// <summary>Number of settings matching the current query, for the status text on the right of the search bar.</summary>
        internal static int MatchCount { get; private set; }

        /// <summary>Whether a query is currently in effect.</summary>
        internal static bool HasQuery => SearchQuery.Tokenize(query).Length > 0;

        /// <summary>Records one strikeable place on screen (see <see cref="Strikeable"/>); returns null when both label and control are null.</summary>
        internal static Strikeable Strike(FillBlock label, aBtn control = null)
        {
            return label == null && control == null ? null : new Strikeable(label, control);
        }

        /// <summary>Gets a page's record table, creating it if missing.</summary>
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
        /// Drops the record tables and the query: called when a new settings screen starts construction and when the old one is torn down. Struck items are not restored here; undoing the filter is up to the search bar (<see cref="CLSearchRow.Reset"/>).
        /// </summary>
        internal static void Clear()
        {
            tabs.Clear();
            query = "";
            MatchCount = 0;
        }

        /// <summary>Strikes through again for the query string (empty string = restore everything).</summary>
        internal static void Apply(string newQuery)
        {
            query = newQuery ?? "";
            Refresh();
        }

        /// <summary>Recomputes for the current query; called after a new page is recorded or when the query changes.</summary>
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
                    // A filtering failure must not bring down the whole settings screen; at worst it stays half-filtered, and clearing the search box recovers.
                    CLAPI.Errors.Report(e, $"filtering the settings screen on tab {tab.Key ?? "main"}");
                }
            }

            MatchCount = matched;

            ModSettingsPage.OnFiltered(tokens.Length > 0);
#if AIC_030_OR_GREATER
            SettingsTabs.OnFiltered(tokens.Length > 0);
#endif
        }

        /// <summary>Whether a section matches the query: <paramref name="title"/> (the page title, may be null), the section title, or any row's label or description. Same rule as <see cref="ApplyTab"/>.</summary>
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

        /// <summary>Filters one page. When the page or section title matches, every row in the section counts as matching; when no row in a section matches, its title is struck through too.</summary>
        static void ApplyTab(TabRecorder tab, string[] tokens, ref int matched)
        {
            // Unity's fake null: the page may have been destroyed with the screen.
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
