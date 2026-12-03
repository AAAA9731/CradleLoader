using System;
using System.Collections.Generic;
using System.Reflection;
using CradleLoader.Localization;
using CradleLoader.UI;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.Settings.UI
{
    /// <summary>
    /// 原版设置界面里的模组设置页：第一页底部加一个"模组设置"按钮，点进去后原版设置窗口从左边往右缩，让出的位置摆一个新窗口列出模组名字，
    /// 列表最下面是"返回"按钮；原版窗口里换成选中模组的全部分区。
    /// 右侧内容的做法照搬原版"摇杆灵敏度"子页：页本身是 <c>BxOut</c> 下的一个 tab，打开时用原版 <c>fineTabVisibility</c> 换上它并收起分类页签行。
    /// 取消键先从右侧回到左侧列表，再按一次回到第一页。每个模组的面板在设置界面构造时就全部建好，切换模组只是换哪块面板参与排版，
    /// 所以搜索能跨模组判断命中：没有命中的模组在左侧灰掉，面板里不匹配的行划去，"模组设置"按钮在所有模组都没命中时划去。
    /// 全局单例，同一时刻只有一个设置界面立着。
    /// </summary>
    internal static class ModSettingsPage
    {
        /// <summary>第一页上那个按钮的检索名；带 <c>plrs_</c> 前缀免得撞上原版的名字。原版按这个名字记住返回时该选中谁。</summary>
        const string OpenButtonName = "plrs_mods";

        const string PageName = "plrs_mods_page";
        const string ListWindowName = "plrs_mods_window";
        const string ListName = "plrs_mods_list";
        const string BackButtonName = "plrs_mods_back";
        const string PanelPrefix = "plrs_mods_panel_";
        const string ListButtonPrefix = "plrs_mods_btn_";

        /// <summary>搜索登记里模组面板的页 key 前缀，见 <see cref="SettingsSearchFilter.TabRecorder.Key"/>。</summary>
        const string RecordKeyPrefix = "mods/";

        /// <summary>按钮尺寸取原版"按键设置""重置"按钮的值。</summary>
        const float OpenButtonWidth = 246f;
        const float OpenButtonLineHeight = 32f;

        /// <summary>列表窗口顶上标题行与底下"返回"按钮的高度。</summary>
        const float TitleHeight = 30f;
        const float BackButtonHeight = 32f;

        /// <summary>列表窗口占原版窗口宽度的比例与上下限。</summary>
        const float ListWidthRatio = 0.3f;
        const float ListMinWidth = 170f;
        const float ListMaxWidth = 230f;
        const float ListButtonHeight = 30f;
        const float ListMargin = 4f;

        /// <summary>列表窗口的左右留白；原版窗口的留白（标题画面 28）对这么窄的窗口太宽。</summary>
        const float ListWindowMarginLR = 14f;

        /// <summary>两个窗口之间的间距。</summary>
        const float WindowGap = 10f;

        /// <summary>出现动画：方向 0（从右往左滑进来），与原版设置面板一致。</summary>
        const int AppearDir = 0;
        const float AppearLen = 30f;

        /// <summary>面板左右留白，原版分类页（<c>setBoxMainStencil</c>）是 22，面板窄一些，收一点。</summary>
        const float PanelMarginLR = 12f;
        const float PanelScrollMargin = 8f;

        /// <summary>
        /// 两边滚动区各自的遮罩编号。面板与原版分类页一样用 238（两者不会同时显示），列表另取一个不和原版冲突的值；
        /// 用同一个值会让一边滚出边界的内容画进另一边。
        /// </summary>
        const int PanelStencil = 238;
        const int ListStencil = 236;

        /// <summary>与原版文字同色。</summary>
        const uint TextColor = 4283780170u;

#if !AIC_030_OR_GREATER
        /// <summary>0.29 的原版按 key 管理页（<c>UiCFG.OTab</c>），模组设置页也登记一个 key。</summary>
        const string PageKey = "PLRS_MODS";
#endif

        /// <summary>左侧列表里的一个模组。</summary>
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

        /// <summary>左侧列表窗口：自建一个窗口族挂在原版窗口的父物体下，坐标、深度与原版窗口一致，开关全由这里控制。</summary>
        static GameObject host;
        static UiBoxDesignerFamily family;
        static UiBoxDesigner window;
        static aBtn backButton;

        /// <summary>列表窗口宽度 + 间距，即原版窗口打开模组设置页时要缩掉的宽度。</summary>
        static float shrink;
        static float listWidth;

        /// <summary>打开前原版窗口的大小与位置，退出时原样放回。</summary>
        static float savedW;
        static float savedH;
        static float savedX;
        static float savedY;

#if AIC_030_OR_GREATER
        static Designer returnTo;
#else
        static string returnKey;
#endif

        /// <summary><paramref name="cfg"/> 当前是否停在模组设置页。</summary>
        internal static bool IsOpen(UiCFG cfg) => open && cfg != null && ReferenceEquals(owner, cfg);

        // ================== 构造 ==================

        /// <summary>
        /// 第一页内容建好时（官方 <c>FnCfgTabCreateAfter</c> 委托里）在页尾加"模组设置"按钮，并登记进搜索：
        /// 任一模组有命中时按钮保持可用，否则划去。此时 <c>BxOut</c> 的挂载目标就是 <paramref name="tab"/>。
        /// </summary>
        /// <param name="key">该页的页签 key（0.30 为 <c>general</c>，0.29 为 null）。</param>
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
        /// <c>UiCFG</c> 构造完（所有原版页都已建好）：建出模组设置页和左侧列表窗口，先藏起来。
        /// 页的宽度是原版分类页的宽度减去打开时窗口缩掉的宽度，高度再加上分类页签行的高度，因为打开时页签行会收起。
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
                // 建到一半的页已经挂在原版窗口里了，先把它藏回去，免得画在第一页下面；之后由调用方 Forget。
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

            // 面板之间互相顶替，宽高都与页相同。
            float panelWidth = page.use_w;
            int settingCount = 0;
            for (int i = 0; i < mods.Count; i++)
            {
                settingCount += BuildPanel(cfg, mods[i], i, panelWidth, height);
            }

            // 页的大小是定死的，不让 endTab 按内容撑大（各模组面板在建的时候会排成好几行）。
            box.endTab(extend_by_using_size: false);

            BuildWindow(cfg, box);

            // 只让一块面板参与排版。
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

        /// <summary>把已注册的分区按声明它的程序集归到模组名下；CradleLoader 自己的分区排序权重最小，排在最前。</summary>
        static void Collect()
        {
            var byOwner = new Dictionary<object, Mod>();
            foreach (SettingGroup group in CLAPI.Settings.Groups)
            {
                object key = (object)group.OwnerAssembly ?? group;
                if (!byOwner.TryGetValue(key, out Mod mod))
                {
                    mod = new Mod(NameOf(group));
                    byOwner[key] = mod;
                    mods.Add(mod);
                }

                mod.Groups.Add(group);
            }
        }

        /// <summary>列表里显示的模组名：模组包用包名，普通插件用插件名，都对不上时用分区标题。</summary>
        static string NameOf(SettingGroup group)
        {
            if (group.IsLoaderGroup)
            {
                return CLStrings.ProductName;
            }

            Assembly assembly = group.OwnerAssembly;
            string name = Loader.Packages.ModPackageRegistry.Of(assembly)?.Name;
            if (string.IsNullOrEmpty(name) && assembly != null)
            {
                foreach (BepInEx.PluginInfo plugin in CLAPI.Modules.Plugins)
                {
                    if (plugin.Instance != null && plugin.Instance.GetType().Assembly == assembly)
                    {
                        name = plugin.Metadata?.Name;
                        break;
                    }
                }
            }

            return string.IsNullOrEmpty(name) ? group.DisplayTitle : name;
        }

        /// <summary>
        /// 左侧列表窗口：顶上标题，中间是可滚动的模组列表，最下面固定一个"返回"按钮。
        /// 窗口与原版窗口同高，边框样式取原版窗口的。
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

            // use_h 已扣掉标题行和它下面的间距，只需再留出"返回"按钮那一行。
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
            // 上下首尾不在列表里循环，接到"返回"按钮上（见下）。
            list.selectable_loop = 0;
            list.use_button_connection = true;
            list.init();

            for (int i = 0; i < mods.Count; i++)
            {
                Mod mod = mods[i];
                // 普通 Designer 的 addButton 建的是基类 aBtn，"row" 皮肤会落到不带高亮的 ButtonSkinRow；原版界面用的是 aBtnNel。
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

            // 列表首尾与"返回"按钮首尾相接，上下键能在列表和按钮之间转圈。
            aBtn first = mods[0].Button;
            aBtn last = mods[mods.Count - 1].Button;
            if (first != null && last != null && backButton != null)
            {
                last.setNaviB(backButton, reversible: true, important: true);
                backButton.setNaviB(first, reversible: true, important: true);
            }

            family.deactivate(immediate: true);
        }

        /// <summary>一个模组的面板：配置照原版分类页（<c>UiCFG.setBoxMainStencil</c>），内容经 <c>BxOut</c> 的挂载链画进去。返回设置项条数。</summary>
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

            // 此刻 BxOut → 页 → 面板是一条挂载链，经 BxOut 加的控件落进面板，名字登记在 BxOut 上。
            int count = CLSettingsScreen.Append(cfg, mod.Record, mod.Groups);
            page.endTab();

            // 新建的块默认参与排版；除第一块外先熄掉，免得后面的面板被挤到下一行再往下排。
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

        /// <summary>左侧按钮按右键进对应面板；面板里左右键用来改值，回列表靠取消键（见 <see cref="Run"/>）。</summary>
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

        /// <summary>分类页签行连同它下面的间距占的高度；打开模组设置页时这一行收起，页往上占满。</summary>
        static float TabRowHeight(UiCFG cfg)
        {
#if AIC_030_OR_GREATER
            Designer row = cfg.DsTabCR;
#else
            Designer row = cfg.DsTabSp;
#endif
            return row == null ? 0f : row.get_sheight_px() + cfg.BxOut.item_margin_y_px;
        }

        /// <summary>建好之后藏起来：让原版把当前分类页重新摆一遍，模组设置页不在其中。</summary>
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

        // ================== 进出 ==================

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
            // 记下按钮，回来时原版按这个记录选中它。
            cfg.saveCurrentSelectingOnTab();
            returnTo = cfg.CurShowingTab;
            if (cfg.RTabCR != null)
            {
                cfg.RTabCR.lr_input = false;
            }

            // 先缩窗口再换页：换页时按新宽度排版。右边缘不动，左边缘往右让出列表窗口的位置。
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

        /// <summary>该显示哪个模组：上次看的那个；它被搜索灰掉而别的模组有命中时，换成第一个有命中的。</summary>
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

        /// <summary>回到进来之前的分类页，选中"模组设置"按钮。</summary>
        internal static void Close(UiCFG cfg)
        {
            if (!IsOpen(cfg))
            {
                return;
            }

            open = false;
            CLSettingsScreen.ShowDescription(cfg, null, null);
            // Unity 的假 null：场景卸载时窗口可能已先没了，?. 拦不住。
            if (family != null)
            {
                family.deactivate();
            }

            UiBoxDesigner box = cfg.BxOut;
            // 设置界面正在收起时不做动画，直接放回原位，下次打开由原版自己摆。
            Resize(box, savedW, savedX, animate: box.isActive());
#if AIC_030_OR_GREATER
            if (cfg.RTabCR != null)
            {
                cfg.RTabCR.lr_input = true;
            }

            cfg.fineTabVisibility(returnTo ?? cfg.ATabCateg[0], select_memory_selection: true);
            returnTo = null;
            cfg.showDescTab();

            // 停在模组设置页期间搜索词变了的话，进来时的分类页可能已被锁住；原版切页那一步当时跳过了，这里补上。
            SettingsTabs.OnFiltered(SettingsSearchFilter.HasQuery);
#else
            cfg.fineTabVisibility(string.IsNullOrEmpty(returnKey) ? UiCFG.tab_main : returnKey, select_memory_selection: true);
            returnKey = null;
#endif
            IN.clearPushDown(strong: true);
        }

        /// <summary>改原版窗口的宽度和水平位置，高度与纵向位置不变。</summary>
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
        /// <c>runBoxDesignerEdit</c> 前置：停在模组设置页时接管取消键（原版在这里会直接关掉设置界面）。
        /// 光标在右侧面板里时回到左侧列表，在列表里时回到第一页（同"返回"按钮）。返回 true 表示已接管，原方法不执行。
        /// </summary>
        internal static bool Run(UiCFG cfg)
        {
            if (!IsOpen(cfg) || cfg.ui_state != UiCFG.STATE.ACTIVE)
            {
                return false;
            }

            // 数值区正在编辑、文本框正在输入时取消键归它们。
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

        /// <summary>只让 <paramref name="mod"/> 的面板参与排版，左侧对应的名字高亮。</summary>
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

                    // 原版的 active 只在值变化时才开关 GameObject，建面板时 init() 会把它点亮，这里两边对齐。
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
        /// 代替原版 <c>MainBoxRelink</c>（换页时调）：原版把当前页的首末行和标题画面底部的"确定/取消"栏上下相接，
        /// 但模组设置页的一行是整块面板，原版会把面板里所有控件都接到底栏上，上下键就在面板里走不动了。
        /// 这里只把正在显示的那块面板的首末行接上去。返回 false 表示当前页不是模组设置页，交给原版。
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

        // ================== 搜索 ==================

        /// <summary>"模组设置"按钮的命中条件：任一模组有命中（模组名、分区标题、设置项标签或说明）。</summary>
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

        /// <summary>过滤之后：没有命中的模组在左侧灰掉。面板里的行由搜索过滤自己划。</summary>
        internal static void OnFiltered(bool querying)
        {
            foreach (Mod mod in mods)
            {
                mod.Strike?.Set(querying && mod.Record != null && !mod.Record.Matched);
            }

            // 正在看的模组被灰掉了就换到第一个有命中的，免得右边一整块都是划掉的。
            if (shown != null)
            {
                Show(Preferred());
            }
        }

        // ================== 收尾 ==================

        /// <summary>设置界面收起之前（<c>deactivateDesigner</c>）先退回第一页，下次打开从第一页开始。</summary>
        internal static void BeforeDeactivate(UiCFG cfg) => Close(cfg);

        /// <summary>界面拆掉（或新的界面开始构造）时松开引用；<paramref name="cfg"/> 为 null 表示无条件。</summary>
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

        /// <summary>模组填的名字原样显示，去掉 '&lt;' 免得被按钮皮肤当成标签。</summary>
        static string Plain(string text) => string.IsNullOrEmpty(text) ? "" : text.Replace("<", "");
    }
}
