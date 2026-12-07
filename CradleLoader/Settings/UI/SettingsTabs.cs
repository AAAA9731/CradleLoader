#if AIC_030_OR_GREATER
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using nel;
using XX;

namespace CradleLoader.Settings.UI
{
    /// <summary>
    /// From 0.30 the game's settings screen (<c>UiCFG</c>) is paged by <c>UiCFG.CATEG</c>. This collects CradleLoader's hooks into the paging:
    /// all category pages are built at once for cross-page search, the game's entries and in-page buttons are recorded for search (struck through when not matching), and tabs whose page has no match are disabled.
    /// Mod settings are not on category pages but on the mod settings page (<see cref="ModSettingsPage"/>). The patches are in <c>Patch_UiCFG_Tabs</c>.
    /// </summary>
    internal static class SettingsTabs
    {
        /// <summary>Lookup name of an in-page game button → localization key of its text; search matches on these texts. <c>quit</c> is the "Quit Game" button the in-game menu appends to the general page.</summary>
        static readonly KeyValuePair<string, string>[] extraButtons =
        [
            new("stick_sensitivity", "Stick_sensitivity_adjust"),
            new("keycon", "Keyconfig_title"),
            new("Reset", "Config_reset"),
            new("quit", "Config_Btn_QuitGame"),
        ];

        static readonly Regex markup = new("<[^>]*>", RegexOptions.Compiled);

        /// <summary>The settings screen currently standing; tab locking and left/right switching only apply to it.</summary>
        internal static UiCFG Current { get; private set; }

        // ================== Around construction ==================

        /// <summary>Constructor postfix: builds all category pages not built yet.</summary>
        internal static void AfterConstruct(UiCFG cfg)
        {
            Current = cfg;
            try
            {
                BuildAllTabs(cfg);
            }
            catch (Exception e)
            {
                CLAPI.Errors.Report(e, "building all settings tabs");
            }
        }

        /// <summary>Releases references when the screen is torn down.</summary>
        internal static void Forget(UiCFG cfg)
        {
            if (ReferenceEquals(Current, cfg))
            {
                Current = null;
            }
        }

        /// <summary>
        /// The game builds a page's content only the first time it is switched to; search must judge matches across pages, so all pages are built right after construction.
        /// Building a page switches <c>BxOut</c>'s attach target to that page, so the current page's visibility must be restored afterwards.
        /// </summary>
        static void BuildAllTabs(UiCFG cfg)
        {
            string[] keys = cfg.Atab_keys;
            if (keys == null)
            {
                return;
            }

            Designer showing = cfg.CurShowingTab;
            bool built = false;
            foreach (string key in keys)
            {
                if (!FEnum<UiCFG.CATEG>.TryParse(key, out UiCFG.CATEG value)
                    || (uint)value >= (uint)cfg.ATabCateg.Length)
                {
                    continue;
                }

                Designer tab = cfg.ATabCateg[(uint)value];
                if (tab == null || tab.getRowManager().has_content)
                {
                    continue;
                }

                cfg.BxOut.endTab();
                cfg.createBoxDesignerContentMain(tab, value);
                built = true;
            }

            if (built)
            {
                cfg.BxOut.endTab();
                if (showing != null)
                {
                    cfg.fineTabVisibility(showing);
                }

                HideInactiveTabs(cfg);
            }
        }

        /// <summary>
        /// The game's <c>DsnMem.active</c> only calls <c>SetActive</c> on the GameObject when the value changes. Pages built early are already "inactive" in the row manager,
        /// but building content (<c>init()</c> etc.) lights up the page's GameObject, and setting "inactive" again does not change the value, so it is not switched off;
        /// those pages then take no part in layout yet still draw outside the panel. This switches off every page "registered inactive but with its GameObject lit", making both sides agree again.
        /// </summary>
        internal static void HideInactiveTabs(UiCFG cfg)
        {
            DesignerRowMem rows = cfg.BxOut.getRowManager();
            int count = rows.block_count;
            for (int i = 0; i < count; i++)
            {
                DesignerRowMem.DsnMem mem = rows.getBlockMemoryByIndex(i);
                if (mem?.Blk is Designer && !mem.active)
                {
                    UnityEngine.GameObject go = mem.Blk.getTransform().gameObject;
                    if (go.activeSelf)
                    {
                        go.SetActive(false);
                    }
                }
            }
        }

        // ================== After each page is built ==================

        /// <summary>
        /// Postfix of <c>createBoxDesignerContentMain</c>: the game's entries and in-page buttons are now drawn on this page, so record them for search.
        /// </summary>
        internal static void OnTabContentCreated(UiCFG cfg, Designer tab, UiCFG.CATEG category)
        {
            if (tab == null)
            {
                return;
            }

            SettingsSearchFilter.TabRecorder record = SettingsSearchFilter.OpenTab(tab, category.ToString());

            List<CfgEntry>[] all = cfg.AAEntry;
            if ((uint)category < (uint)all.Length && all[(uint)category] != null)
            {
                foreach (CfgEntry entry in all[(uint)category])
                {
                    if (entry.ElemP == null && entry.ElemMeter == null)
                    {
                        continue;
                    }

                    SettingsSearchFilter.ItemRecorder item = record.AddItem(true, Plain(MarkupOf(entry)), DescriptionOf(entry));
                    item.View = SettingsSearchFilter.Strike(entry.ElemP, entry.ElemMeter);
                }
            }

            foreach (KeyValuePair<string, string> extra in extraButtons)
            {
                aBtn button = tab.getBtn(extra.Key);
                if (button == null)
                {
                    continue;
                }

                SettingsSearchFilter.ItemRecorder item = record.AddItem(false, Plain(TX.Get(extra.Value)));
                item.View = SettingsSearchFilter.Strike(null, button);
            }

            // A page built only while a search is in progress (should not happen, since all pages are built at construction) must apply the current query right away.
            if (SettingsSearchFilter.HasQuery)
            {
                SettingsSearchFilter.Refresh();
            }
        }

        /// <summary>Rich text of a game entry's label, the same text the game uses when drawing the label.</summary>
        static string MarkupOf(CfgEntry entry)
        {
            using STB stb = TX.PopBld();
            entry.getTextContentTo(stb);
            return stb.ToString();
        }

        /// <summary>The same description as the default branch of the game's <c>fnShowDesc</c>: special settings ask CFGSP first, the rest look up <c>Config_desc_&lt;key&gt;</c>.</summary>
        static string DescriptionOf(CfgEntry entry)
        {
            using STB stb = TX.PopBld();
            if (!CFGSP.getSpecialDesc(entry.key, stb))
            {
                stb.AddTxA("Config_desc_" + entry.key, error_input_raw: false, insert_at: -1, no_error: true);
            }

            return Plain(stb.ToString());
        }

        static string Plain(string text) => string.IsNullOrEmpty(text) ? "" : markup.Replace(text, "");

        // ================== Tab state after search ==================

        /// <summary>
        /// Called after filtering: tabs with no match for the query are locked (grayed out, unclickable); clearing the query unlocks all.
        /// If the current page is locked, switches to the first available page without going through the game's tab callback, so focus does not jump away from the search box. Does not switch while on the mod settings page, so that page is not replaced.
        /// </summary>
        internal static void OnFiltered(bool querying)
        {
            UiCFG cfg = Current;
            ColumnRowNel row = cfg?.RTabCR;
            if (row == null)
            {
                return;
            }

            foreach (SettingsSearchFilter.TabRecorder tab in SettingsSearchFilter.Tabs)
            {
                if (tab.Key == null)
                {
                    continue;
                }

                aBtn button = FindTabButton(row, tab.Key);
                if (button == null)
                {
                    continue;
                }

                bool locked = querying && !tab.Matched;
                if (button.isLocked() != locked)
                {
                    // no_change_binding: only gray out, do not let the game hide the button entirely.
                    button.SetLocked(locked, fine_flag: true, no_change_binding: true);
                }
            }

            if (ModSettingsPage.IsOpen(cfg))
            {
                return;
            }

            int current = row.getValue();
            aBtn currentButton = current >= 0 && current < row.Length ? row.Get(current) : null;
            if (currentButton == null || !currentButton.isLocked())
            {
                return;
            }

            for (int i = 0; i < row.Length; i++)
            {
                aBtn candidate = row.Get(i);
                if (candidate != null && !candidate.isLocked())
                {
                    row.setValue(i, call_bindings: false);
                    cfg.fineTabVisibility(candidate.title);
                    return;
                }
            }
        }

        static aBtn FindTabButton(ColumnRowNel row, string key)
        {
            for (int i = 0; i < row.Length; i++)
            {
                aBtn button = row.Get(i);
                if (button != null && button.title == key)
                {
                    return button;
                }
            }

            return null;
        }

        /// <summary>
        /// Prefix of <c>ColumnRow.fnSlided</c>: left/right keys / LT RT skip locked tabs when switching pages. Returns false when no tab is available, skipping the original method.
        /// </summary>
        internal static bool AdjustSlide(ColumnRow row, ref int move)
        {
            UiCFG cfg = Current;
            if (cfg == null || move == 0 || !ReferenceEquals(row, cfg.RTabCR))
            {
                return true;
            }

            int length = row.Length;
            int direction = Math.Sign(move);
            int current = row.getValue();
            for (int step = 1; step < length; step++)
            {
                int index = ((current + direction * step) % length + length) % length;
                aBtn button = row.Get(index);
                if (button != null && !button.isLocked())
                {
                    move = direction * step;
                    return true;
                }
            }

            return false;
        }
    }
}
#endif
