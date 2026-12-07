using System;
using System.Collections.Generic;
using System.Reflection;
using CradleLoader.Localization;
using CradleLoader.Infra;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.Settings.UI
{
    /// <summary>
    /// The mod settings page inside the game's settings screen: a "Mod Settings" button at the bottom of the first page; clicking it shrinks the game's settings window from the left and places a new window listing mod names in the freed space,
    /// with a "Back" button at the bottom of the list; the game's window switches to all sections of the selected mod.
    /// The right-hand content copies the game's "stick sensitivity" sub-page: the page is a tab under <c>BxOut</c>, swapped in with the game's <c>fineTabVisibility</c> on open while the category tab row is collapsed.
    /// The cancel key first returns from the right to the list on the left, and a second press returns to the first page. Every mod's panel is built when the settings screen is constructed, and switching mods only changes which panel takes part in layout,
    /// so search can judge matches across mods: mods without matches are grayed out on the left, non-matching rows in a panel are struck through, and the "Mod Settings" button is struck through when no mod matches.
    /// A global singleton; only one settings screen stands at a time.
    /// </summary>
    internal static class ModSettingsPage
    {
        /// <summary>Lookup name of the button on the first page; the <c>plrs_</c> prefix avoids clashing with the game's names. The game uses this name to remember what to select on return.</summary>
        const string OpenButtonName = "plrs_mods";

        const string PageName = "plrs_mods_page";
        const string ListWindowName = "plrs_mods_window";
        const string ListName = "plrs_mods_list";
        const string BackButtonName = "plrs_mods_back";
        const string PanelPrefix = "plrs_mods_panel_";
        const string ListButtonPrefix = "plrs_mods_btn_";

        /// <summary>Page key prefix of mod panels in the search records; see <see cref="SettingsSearchFilter.TabRecorder.Key"/>.</summary>
        const string RecordKeyPrefix = "mods/";

        /// <summary>Button size, taken from the game's "Key Config" and "Reset" buttons.</summary>
        const float OpenButtonWidth = 246f;
        const float OpenButtonLineHeight = 32f;

        /// <summary>Height of the title row at the top of the list window and of the "Back" button at the bottom.</summary>
        const float TitleHeight = 30f;
        const float BackButtonHeight = 32f;

        /// <summary>The list window's share of the game window width, with lower and upper limits.</summary>
        const float ListWidthRatio = 0.3f;
        const float ListMinWidth = 170f;
        const float ListMaxWidth = 230f;
        const float ListButtonHeight = 30f;
        const float ListMargin = 4f;

        /// <summary>Left/right margin of the list window; the game window's margin (28 on the title screen) is too wide for such a narrow window.</summary>
        const float ListWindowMarginLR = 14f;

        /// <summary>Gap between the two windows.</summary>
        const float WindowGap = 10f;

        /// <summary>Appear animation: direction 0 (slides in from right to left), same as the game's settings panel.</summary>
        const int AppearDir = 0;
        const float AppearLen = 30f;

        /// <summary>Panel left/right margin; the game's category page (<c>setBoxMainStencil</c>) uses 22, and the panel is narrower, so a bit less.</summary>
        const float PanelMarginLR = 12f;
        const float PanelScrollMargin = 8f;

        /// <summary>
        /// Mask IDs of the two scroll areas. The panel uses 238 like the game's category page (the two are never shown together), and the list takes another value that does not clash with the game;
        /// sharing one value would let content scrolled out of one side draw into the other.
        /// </summary>
        const int PanelStencil = 238;
        const int ListStencil = 236;

        /// <summary>Same color as the game's text.</summary>
        const uint TextColor = 4283780170u;

#if !AIC_030_OR_GREATER
        /// <summary>The game in 0.29 manages pages by key (<c>UiCFG.OTab</c>), so the mod settings page registers a key too.</summary>
        const string PageKey = "PLRS_MODS";
#endif

        /// <summary>One mod in the list on the left.</summary>
        sealed class Mod
        {
            internal Mod(string name)
            {
                Name = name;
            }

            internal string Name { get; }

            internal List<SettingGroup> Groups { get; } = [];

            internal aBtn Button { get; set; }

            internal Designer Panel { get; set; }

            internal SettingsSearchFilter.TabRecorder Record { get; set; }

            internal SettingsSearchFilter.Strikeable Strike { get; set; }
        }

        static readonly List<Mod> mods = [];
        static UiCFG owner;
        static Designer page;
        static Mod shown;
        static bool open;

        /// <summary>The list window on the left: a window family of its own under the game window's parent, with the same coordinates and depth as the game window; opening and closing are controlled entirely here.</summary>
        static GameObject host;
        static UiBoxDesignerFamily family;
        static UiBoxDesigner window;
        static aBtn backButton;

        /// <summary>List window width + gap, i.e. how much the game window shrinks when the mod settings page opens.</summary>
        static float shrink;
        static float listWidth;

        /// <summary>The game window's size and position before opening, restored on exit.</summary>
        static float savedW;
        static float savedH;
        static float savedX;
        static float savedY;

#if AIC_030_OR_GREATER
        static Designer returnTo;
#else
        static string returnKey;
#endif

        /// <summary>Whether <paramref name="cfg"/> is currently on the mod settings page.</summary>
        internal static bool IsOpen(UiCFG cfg) => open && cfg != null && ReferenceEquals(owner, cfg);

        // ================== Construction ==================

        /// <summary>
        /// When the first page's content is built (in the game's <c>FnCfgTabCreateAfter</c> delegate), adds the "Mod Settings" button at the page end and records it for search:
        /// the button stays usable while any mod matches and is struck through otherwise. At this point <c>BxOut</c>'s attach target is <paramref name="tab"/>.
        /// </summary>
        /// <param name="cfg">The game's settings screen.</param>
        /// <param name="tab">Content container of the first page; the button is recorded in its search records.</param>
        /// <param name="key">The page's tab key (<c>general</c> in 0.30, null in 0.29).</param>
        internal static void AddOpenButton(UiCFG cfg, Designer tab, string key)
        {
            UiBoxDesigner box = cfg.BxOut;
            string text = CLAPI.Localization.Text(CLStrings.ModsPage);
            aBtn button = box.Br().addButton(new DsnDataButton
            {
                name = OpenButtonName,
                title = OpenButtonName,
                skin_title = Plain(text),
                w = OpenButtonWidth,
                h = OpenButtonLineHeight * TX.countLine(text),
                fnClick = _ =>
                {
                    Open(cfg);
                    return true;
                },
                fnHover = b => CLSettingsScreen.ShowDescription(cfg, b, CLAPI.Localization.Text(CLStrings.ModsPageDesc)),
            });

            SettingsSearchFilter.ItemRecorder item = SettingsSearchFilter.OpenTab(tab, key).AddItem(AnyModMatches, text);
            item.View = SettingsSearchFilter.Strike(null, button);
        }

        /// <summary>
        /// After the <c>UiCFG</c> is constructed (all of the game's pages built): builds the mod settings page and the list window on the left, hidden for now.
        /// The page width is the game category page's width minus the width the window shrinks by on open, and its height adds the category tab row height, since the tab row collapses on open.
        /// </summary>
        internal static void Build(UiCFG cfg)
        {
            Forget(null);
            owner = cfg;
            Collect();
            if (mods.Count == 0)
            {
                return;
            }

            UiBoxDesigner box = cfg.BxOut;
            Designer sample = SampleTab(cfg);
            if (box == null || sample == null)
            {
                return;
            }

            listWidth = Mathf.Clamp(box.w * ListWidthRatio, ListMinWidth, ListMaxWidth);
            shrink = listWidth + WindowGap;
            float width = sample.get_swidth_px() - shrink;
            float height = sample.get_sheight_px() + TabRowHeight(cfg);

            box.endTab();
            try
            {
                BuildPage(cfg, box, width, height);
            }
            catch
            {
                // The half-built page is already attached to the game window; hide it again so it does not draw below the first page; the caller then Forgets it.
                try
                {
                    box.endTab(extend_by_using_size: false);
                    Hide(cfg);
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning($"[CradleLoader.Settings] Could not hide the half-built mod settings page: {e.Message}");
                }

                throw;
            }
        }

        static void BuildPage(UiCFG cfg, UiBoxDesigner box, float width, float height)
        {
            page = box.addTab(PageName, width, height, width, height);
            page.margin_in_lr = 0f;
            page.margin_in_tb = 0f;
            page.item_margin_x_px = 0f;
            page.item_margin_y_px = 0f;
            page.alignx = ALIGN.LEFT;
            page.init();

            // Panels replace each other and share the page's width and height.
            float panelWidth = page.use_w;
            int settingCount = 0;
            for (int i = 0; i < mods.Count; i++)
            {
                settingCount += BuildPanel(cfg, mods[i], i, panelWidth, height);
            }

            // The page size is fixed; do not let endTab grow it to the content (each mod panel lays out in several rows while being built).
            box.endTab(extend_by_using_size: false);

            BuildWindow(cfg, box);

            // Only one panel takes part in layout.
            shown = null;
            Show(mods[0]);
            ConnectListToPanels();

            Hide(cfg);
            Plugin.Logger.LogInfo($"[CradleLoader.Settings] Built the mod settings page: {mods.Count} mods, {settingCount} settings.");

            if (SettingsSearchFilter.HasQuery)
            {
                SettingsSearchFilter.Refresh();
            }
        }

        /// <summary>Files registered sections under mod names by their declaring assembly; CradleLoader's own sections have the lowest sort weight and come first.</summary>
        static void Collect()
        {
            var byOwner = new Dictionary<Assembly, Mod>();
            foreach (SettingGroup group in CLAPI.Settings.Groups)
            {
                if (!byOwner.TryGetValue(group.OwnerAssembly, out Mod mod))
                {
                    mod = new Mod(NameOf(group));
                    byOwner[group.OwnerAssembly] = mod;
                    mods.Add(mod);
                }

                mod.Groups.Add(group);
            }
        }

        /// <summary>Mod name shown in the list: the package name for mod packages, the plugin name for plain plugins, the section title when neither matches.</summary>
        static string NameOf(SettingGroup group)
        {
            if (group.IsLoaderGroup)
            {
                return CLStrings.ProductName;
            }

            return Loader.ModulesAPI.ModNameOf(group.OwnerAssembly) ?? group.DisplayTitle;
        }

        /// <summary>
        /// The list window on the left: a title at the top, a scrollable mod list in the middle, and a fixed "Back" button at the bottom.
        /// The window has the same height as the game window and takes its border style.
        /// </summary>
        static void BuildWindow(UiCFG cfg, UiBoxDesigner box)
        {
            host = IN.CreateGob(box.transform.parent.gameObject, "-" + ListWindowName);
            IN.setZ(host.transform, box.transform.localPosition.z);
            family = host.AddComponent<UiBoxDesignerFamily>();
            window = family.Create(ListWindowName, 0f, 0f, listWidth, box.h, -1, AppearLen, UiBoxDesignerFamily.MASKTYPE.NO_MASK);
            window.getBox().frametype = box.getBox().frametype;
            window.use_scroll = false;
            window.margin_in_lr = ListWindowMarginLR;
            window.margin_in_tb = box.margin_in_tb;
            window.item_margin_x_px = 0f;
            window.item_margin_y_px = ListMargin * 2f;
            window.alignx = ALIGN.CENTER;
            window.init();

            window.addP(new DsnDataP
            {
                text = CLAPI.Localization.Text(CLStrings.ModsPage),
                size = 18f * (X.ENG_MODE ? 0.7f : 1f),
                alignx = ALIGN.CENTER,
                aligny = ALIGNY.MIDDLE,
                Col = MTRX.ColTrnsp,
                TxCol = C32.d2c(TextColor),
                swidth = window.use_w,
                sheight = TitleHeight,
                text_auto_condense = true,
                html = false,
            });
            window.Br();

            // use_h already excludes the title row and the gap below it; only the "Back" button row needs to be left.
            float listHeight = Math.Max(ListButtonHeight,
                window.use_h - BackButtonHeight - window.item_margin_y_px - 2f);
            Designer list = window.addTab(ListName, window.use_w, listHeight, window.use_w, listHeight, use_scroll: true);
            list.stencil_ref = ListStencil;
            list.margin_in_lr = 0f;
            list.margin_in_tb = 0f;
            list.scrolling_margin_in_lr = ListMargin;
            list.scrolling_margin_in_tb = ListMargin;
            list.item_margin_x_px = 0f;
            list.item_margin_y_px = ListMargin;
            list.alignx = ALIGN.CENTER;
            // Up/down at the ends does not loop within the list but goes to the "Back" button (see below).
            list.selectable_loop = 0;
            list.use_button_connection = true;
            list.init();

            for (int i = 0; i < mods.Count; i++)
            {
                Mod mod = mods[i];
                // addButton on a plain Designer creates the base aBtn, and the "row" skin falls back to ButtonSkinRow without highlight; the game's UI uses aBtnNel.
                mod.Button = list.addButtonT<aBtnNel>(new DsnDataButton
                {
                    name = ListButtonPrefix + i,
                    title = ListButtonPrefix + i,
                    skin = "row",
                    skin_title = Plain(mod.Name),
                    w = list.use_w,
                    h = ListButtonHeight,
                    fnHover = _ =>
                    {
                        Show(mod);
                        return true;
                    },
                    fnClick = _ =>
                    {
                        EnterPanel(mod);
                        return true;
                    },
                });
                mod.Strike = SettingsSearchFilter.Strike(null, mod.Button);
                list.Br();
            }

            window.endTab();
            window.Br();

            string back = CLAPI.Localization.Text(CLStrings.ModsPageBack);
            backButton = window.addButton(new DsnDataButton
            {
                name = BackButtonName,
                title = BackButtonName,
                skin_title = Plain(back),
                w = window.use_w,
                h = BackButtonHeight,
                click_snd = "cancel",
                fnClick = _ =>
                {
                    Close(cfg);
                    return true;
                },
                fnHover = b => CLSettingsScreen.ShowDescription(cfg, b, null),
            });

            // The ends of the list and the "Back" button connect, so up/down keys cycle between the list and the button.
            aBtn first = mods[0].Button;
            aBtn last = mods[mods.Count - 1].Button;
            if (first != null && last != null && backButton != null)
            {
                last.setNaviB(backButton, reversible: true, important: true);
                backButton.setNaviB(first, reversible: true, important: true);
            }

            family.deactivate(immediate: true);
        }

        /// <summary>One mod's panel: configured like the game's category page (<c>UiCFG.setBoxMainStencil</c>), content drawn through <c>BxOut</c>'s attach chain. Returns the number of settings.</summary>
        static int BuildPanel(UiCFG cfg, Mod mod, int index, float width, float height)
        {
            UiBoxDesigner box = cfg.BxOut;
            Designer panel = page.addTab(PanelPrefix + index, width, height, width, height, use_scroll: true);
            panel.stencil_ref = PanelStencil;
            panel.margin_in_tb = 0f;
            panel.margin_in_lr = PanelMarginLR;
            panel.item_margin_x_px = box.item_margin_x_px;
            panel.item_margin_y_px = box.item_margin_y_px;
            panel.scrolling_margin_in_lr = PanelScrollMargin;
            panel.scrolling_margin_in_tb = PanelScrollMargin;
            panel.alignx = ALIGN.LEFT;
            panel.selectable_loop = 2;
            panel.use_button_connection = true;
            panel.init();
            mod.Panel = panel;

            mod.Record = SettingsSearchFilter.OpenTab(panel, RecordKeyPrefix + mod.Name);
            mod.Record.Title = mod.Name;

            // At this point BxOut → page → panel is an attach chain: controls added through BxOut land in the panel, with names registered on BxOut.
            int count = CLSettingsScreen.Append(cfg, mod.Record, mod.Groups);
            page.endTab();

            // New blocks take part in layout by default; switch off all but the first so later panels are not pushed to the next row and further down.
            if (index > 0)
            {
                DesignerRowMem.DsnMem mem = page.getRowManager().getBlockMemory(panel);
                if (mem != null)
                {
                    mem.active = false;
                }

                panel.gameObject.SetActive(false);
            }

            return count;
        }

        /// <summary>Right on a list button enters its panel; in the panel left/right change values, and the cancel key returns to the list (see <see cref="Run"/>).</summary>
        static void ConnectListToPanels()
        {
            foreach (Mod mod in mods)
            {
                aBtn first = mod.Panel?.getBtn(0);
                if (mod.Button != null && first != null)
                {
                    mod.Button.setNaviR(first, reversible: false, important: true);
                }
            }
        }

        static Designer SampleTab(UiCFG cfg)
        {
#if AIC_030_OR_GREATER
            return cfg.CurShowingTab;
#else
            return cfg.OTab.TryGetValue(UiCFG.tab_main, out Designer main) ? main : cfg.CurShowingTab;
#endif
        }

        /// <summary>Height of the category tab row plus the gap below it; the row collapses when the mod settings page opens, and the page takes the space.</summary>
        static float TabRowHeight(UiCFG cfg)
        {
#if AIC_030_OR_GREATER
            Designer row = cfg.DsTabCR;
#else
            Designer row = cfg.DsTabSp;
#endif
            return row == null ? 0f : row.get_sheight_px() + cfg.BxOut.item_margin_y_px;
        }

        /// <summary>Hides after building: lets the game lay out the current category page again, without the mod settings page.</summary>
        static void Hide(UiCFG cfg)
        {
#if AIC_030_OR_GREATER
            cfg.fineTabVisibility(cfg.CurShowingTab);
            SettingsTabs.HideInactiveTabs(cfg);
#else
            cfg.OTab[PageKey] = page;
            cfg.getCurrentShowingTab(out string key);
            cfg.fineTabVisibility(string.IsNullOrEmpty(key) || key == PageKey ? UiCFG.tab_main : key);
#endif
        }

        // ================== Enter and exit ==================

        static void Open(UiCFG cfg)
        {
            if (page == null || window == null || !ReferenceEquals(owner, cfg) || open || mods.Count == 0)
            {
                return;
            }

            open = true;
            UiBoxDesigner box = cfg.BxOut;
            savedW = box.w;
            savedH = box.h;
            savedX = box.getBox().get_deperture_x();
            savedY = box.getBox().get_deperture_y();
#if AIC_030_OR_GREATER
            // Remember the button; on return the game selects it from this record.
            cfg.saveCurrentSelectingOnTab();
            returnTo = cfg.CurShowingTab;
            if (cfg.RTabCR != null)
            {
                cfg.RTabCR.lr_input = false;
            }

            // Shrink the window before switching pages, so the switch lays out at the new width. The right edge stays and the left edge moves right to make room for the list window.
            Resize(box, savedW - shrink, savedX + shrink / 2f, animate: true);
            cfg.fineTabVisibility(page, select_memory_selection: false, show_sp_colmnrow: false, hide_rtabCR: true);
            ButtonSkinDesc.showDescBlockInner(cfg, "", 2);
#else
            cfg.getCurrentShowingTab(out returnKey);
            Resize(box, savedW - shrink, savedX + shrink / 2f, animate: true);
            cfg.fineTabVisibility(PageKey, select_memory_selection: false, show_sp_colmnrow: false);
#endif
            CLSettingsScreen.ShowDescription(cfg, null, null);

            family.activate();
            window.positionD(savedX - savedW / 2f + listWidth / 2f, savedY, AppearDir, AppearLen);

            Mod target = Preferred();
            shown = null;
            Show(target);
            target.Button?.Select();
            IN.clearPushDown(strong: true);
        }

        /// <summary>Which mod to show: the last one viewed; if search grayed it out while another mod matches, the first matching one instead.</summary>
        static Mod Preferred()
        {
            Mod current = shown ?? mods[0];
            if (!IsStruck(current))
            {
                return current;
            }

            foreach (Mod mod in mods)
            {
                if (!IsStruck(mod))
                {
                    return mod;
                }
            }

            return current;
        }

        static bool IsStruck(Mod mod)
            => SettingsSearchFilter.HasQuery && mod.Record != null && !mod.Record.Matched;

        /// <summary>Returns to the category page from before entering and selects the "Mod Settings" button.</summary>
        internal static void Close(UiCFG cfg)
        {
            if (!IsOpen(cfg))
            {
                return;
            }

            open = false;
            CLSettingsScreen.ShowDescription(cfg, null, null);
            // Unity's fake null: the window may be gone first during scene unload, which ?. cannot catch.
            if (family != null)
            {
                family.deactivate();
            }

            UiBoxDesigner box = cfg.BxOut;
            // While the settings screen is closing, skip the animation and restore the position directly; the game lays it out itself on the next open.
            Resize(box, savedW, savedX, animate: box.isActive());
#if AIC_030_OR_GREATER
            if (cfg.RTabCR != null)
            {
                cfg.RTabCR.lr_input = true;
            }

            cfg.fineTabVisibility(returnTo ?? cfg.ATabCateg[0], select_memory_selection: true);
            returnTo = null;
            cfg.showDescTab();

            // If the search query changed while on the mod settings page, the category page from before may now be locked; the game skipped its page switch then, so do it here.
            SettingsTabs.OnFiltered(SettingsSearchFilter.HasQuery);
#else
            cfg.fineTabVisibility(string.IsNullOrEmpty(returnKey) ? UiCFG.tab_main : returnKey, select_memory_selection: true);
            returnKey = null;
#endif
            IN.clearPushDown(strong: true);
        }

        /// <summary>Changes the game window's width and horizontal position; height and vertical position stay.</summary>
        static void Resize(UiBoxDesigner box, float width, float x, bool animate)
        {
            if (animate)
            {
                box.WHanim(width, savedH);
                box.position(x, savedY);
            }
            else
            {
                box.WH(width, savedH);
                box.posSetA(x, savedY, x, savedY);
            }

            box.rowRemakeCheck(force: true);
        }

        /// <summary>
        /// Prefix of <c>runBoxDesignerEdit</c>: takes over the cancel key while on the mod settings page (the game would close the settings screen here).
        /// With the cursor in the right panel it returns to the list on the left; in the list it returns to the first page (same as the "Back" button). Returns true when taken over, skipping the original method.
        /// </summary>
        internal static bool Run(UiCFG cfg)
        {
            if (!IsOpen(cfg) || cfg.ui_state != UiCFG.STATE.ACTIVE)
            {
                return false;
            }

            // While a value field is being edited or a text box typed into, the cancel key belongs to them.
            if (!IN.isCancel() || CtSetter.hasFocus() || InputFocus.IsTyping)
            {
                return true;
            }

            SND.Ui.play("cancel");
            aBtn selected = aBtn.PreSelected;
            Mod mod = shown;
            if (mod?.Panel != null && selected != null && mod.Panel.isContainElement(selected) && mod.Button != null)
            {
                mod.Button.Select();
                IN.clearPushDown(strong: true);
            }
            else
            {
                Close(cfg);
            }

            return true;
        }

        /// <summary>Only <paramref name="mod"/>'s panel takes part in layout, and its name on the left is highlighted.</summary>
        static void Show(Mod mod)
        {
            if (mod == null || page == null || ReferenceEquals(mod, shown))
            {
                return;
            }

            shown = mod;
            DesignerRowMem rows = page.getRowManager();
            foreach (Mod each in mods)
            {
                bool active = ReferenceEquals(each, mod);
                if (each.Panel != null)
                {
                    DesignerRowMem.DsnMem mem = rows.getBlockMemory(each.Panel);
                    if (mem != null)
                    {
                        mem.active = active;
                    }

                    // The game's active only toggles the GameObject when the value changes, and init() lights it up when the panel is built, so align both here.
                    if (each.Panel.gameObject.activeSelf != active)
                    {
                        each.Panel.gameObject.SetActive(active);
                    }
                }

                if (each.Button != null && each.Button.get_Skin() is ButtonSkinNelUi skin)
                {
                    skin.hilighted = active;
                }
            }

            page.rowRemakeCheck(force: true);
            if (open && owner != null)
            {
                Relink(owner);
            }
        }

        /// <summary>
        /// Replaces the game's <c>MainBoxRelink</c> (called on page switch): the game links the current page's first and last rows to the "OK/Cancel" bar at the bottom of the title screen,
        /// but a row of the mod settings page is a whole panel, so the game would link every control in the panel to the bar and up/down could not move inside the panel.
        /// This links only the first and last rows of the panel being shown. Returns false when the current page is not the mod settings page, leaving it to the game.
        /// </summary>
        internal static bool Relink(UiCFG cfg)
        {
            if (page == null || !ReferenceEquals(owner, cfg) || !ReferenceEquals(cfg.CurShowingTab, page))
            {
                return false;
            }

            cfg.fineEnable();
            cfg.BxOut.fineNaviConnection();
            Designer panel = shown?.Panel;
            if (panel == null)
            {
                return true;
            }

            panel.fineNaviConnection();
            if (cfg.DsSubmittion != null)
            {
                panel.ConnectVertical(cfg.DsSubmittion, my_top_side: true, my_bottom_side: true, important: true);
            }

            return true;
        }

        static void EnterPanel(Mod mod)
        {
            Show(mod);
            aBtn first = mod.Panel?.getBtn(0);
            first?.Select();
        }

        // ================== Search ==================

        /// <summary>Match condition of the "Mod Settings" button: any mod matches (mod name, section title, setting label or description).</summary>
        static bool AnyModMatches(string[] tokens)
        {
            foreach (SettingGroup group in CLAPI.Settings.Groups)
            {
                if (SettingsSearchFilter.Matches(group, NameOf(group), tokens))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>After filtering: mods with no matches are grayed out on the left. Rows in the panels are struck through by the search filter itself.</summary>
        internal static void OnFiltered(bool querying)
        {
            foreach (Mod mod in mods)
            {
                mod.Strike?.Set(querying && mod.Record != null && !mod.Record.Matched);
            }

            // If the mod being viewed is grayed out, switch to the first matching one so the right side is not entirely struck through.
            if (shown != null)
            {
                Show(Preferred());
            }
        }

        // ================== Cleanup ==================

        /// <summary>Before the settings screen closes (<c>deactivateDesigner</c>), returns to the first page so the next open starts there.</summary>
        internal static void BeforeDeactivate(UiCFG cfg) => Close(cfg);

        /// <summary>Drops references when the screen is torn down (or a new screen starts construction); a null <paramref name="cfg"/> means unconditionally.</summary>
        internal static void Forget(UiCFG cfg)
        {
            if (cfg != null && !ReferenceEquals(owner, cfg))
            {
                return;
            }

            mods.Clear();
            owner = null;
            page = null;
            shown = null;
            open = false;
            backButton = null;
            window = null;
            family = null;
            if (host != null)
            {
                UnityEngine.Object.Destroy(host);
            }

            host = null;
#if AIC_030_OR_GREATER
            returnTo = null;
#else
            returnKey = null;
#endif
        }

        /// <summary>Shows mod-supplied names as is, minus '&lt;' so the button skin does not treat it as a tag.</summary>
        static string Plain(string text) => string.IsNullOrEmpty(text) ? "" : text.Replace("<", "");
    }
}
