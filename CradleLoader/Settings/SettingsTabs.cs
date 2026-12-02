#if AIC_030_OR_GREATER
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using nel;
using XX;

namespace CradleLoader.Settings
{
    /// <summary>
    /// 0.30 起原版设置界面（<c>UiCFG</c>）按 <c>UiCFG.CATEG</c> 分页。这里集中放 CradleLoader 对分页的接入：
    /// 自定义分类映射成枚举之外的新值并建出页签（transpiler 调用的几个替换函数也在这里）、所有分类页一次建好以便跨页搜索、
    /// 原版条目与页内按钮登记进搜索、整页无命中时禁用页签。补丁本身在 CradleLoader.UI 的 <c>Patch_UiCFG_Categories</c>。
    /// </summary>
    internal static class SettingsTabs
    {
        /// <summary>页内原版按钮的检索名 → 按钮文字的本地化 key；搜索靠这些文字匹配。<c>quit</c> 是游戏内菜单追加在 general 页的"退出游戏"。</summary>
        static readonly KeyValuePair<string, string>[] extraButtons =
        [
            new("stick_sensitivity", "Stick_sensitivity_adjust"),
            new("keycon", "Keyconfig_title"),
            new("Reset", "Config_reset"),
            new("quit", "Config_Btn_QuitGame"),
        ];

        static readonly Regex markup = new("<[^>]*>", RegexOptions.Compiled);

        /// <summary>当前立着的设置界面；页签锁定、左右切换都只作用于它。</summary>
        internal static UiCFG Current { get; private set; }

        // ================== transpiler 替换函数（UiCFG 构造函数） ==================

        /// <summary>
        /// 替换"<c>list.Count &gt; 0</c> 才建页"里的 <c>Count</c>：自定义分类没有原版条目，只要放了分区也要建页；
        /// 原版分类（例如通常隐藏的 effects_sp）被模组放了分区时同样要建出来。
        /// </summary>
        internal static int EffectiveCount(List<CfgEntry> entries, int slot)
        {
            int count = entries?.Count ?? 0;
            if (count == 0 && slot != (int)UiCFG.CATEG._MAX
                && SettingsCategories.GroupsIn(SettingsCategories.IdOf((UiCFG.CATEG)slot)).Any())
            {
                return 1;
            }

            return count;
        }

        /// <summary>替换 <c>((CATEG)i).ToString()</c>：自定义分类的页签 key 用分类 Id，原版不变。</summary>
        internal static string KeyOf(ref UiCFG.CATEG value) => SettingsCategories.IdOf(value);

        /// <summary>
        /// 替换 <c>ATabCateg[selection_tab_index]</c>。原版这两处（退出摇杆灵敏度、关闭重置窗口）把"第几个页签"当成枚举值去取页，
        /// 有分类被隐藏、或有自定义分类时取错页甚至取到 null；这里按页签 key 换算回枚举值。
        /// </summary>
        internal static Designer SelectedDesigner(UiCFG cfg)
        {
            string[] keys = cfg.Atab_keys;
            int index = UiCFG.selection_tab_index;
            if (keys != null && index >= 0 && index < keys.Length
                && FEnum<UiCFG.CATEG>.TryParse(keys[index], out UiCFG.CATEG value)
                && (uint)value < (uint)cfg.ATabCateg.Length)
            {
                return cfg.ATabCateg[(uint)value] ?? cfg.CurShowingTab;
            }

            return cfg.CurShowingTab;
        }

        // ================== 构造前后 ==================

        /// <summary>构造函数前置：分配自定义分类的枚举值，并把按枚举值索引的静态数组撑到够大。</summary>
        internal static void BeforeConstruct()
        {
            SettingsCategories.Seal();
            CLAPI.Enums.For<UiCFG.CATEG>().EnsureCapacity(ref UiCFG.Atab_pre_selection);
        }

        /// <summary>构造函数后置：给自定义页签换上图标或标题，再把还没建的分类页全部建好。</summary>
        internal static void AfterConstruct(UiCFG cfg)
        {
            Current = cfg;
            try
            {
                DecorateCustomTabs(cfg);
            }
            catch (Exception e)
            {
                CLAPI.Errors.Report(e, "decorating the custom settings tabs");
            }

            try
            {
                BuildAllTabs(cfg);
            }
            catch (Exception e)
            {
                CLAPI.Errors.Report(e, "building all settings tabs");
            }
        }

        /// <summary>界面拆掉时松开引用。</summary>
        internal static void Forget(UiCFG cfg)
        {
            if (ReferenceEquals(Current, cfg))
            {
                Current = null;
            }
        }

        static void DecorateCustomTabs(UiCFG cfg)
        {
            ColumnRowNel row = cfg.RTabCR;
            if (row == null)
            {
                return;
            }

            for (int i = 0; i < row.Length; i++)
            {
                aBtn button = row.Get(i);
                if (button == null || !SettingsCategories.IsCustomKey(button.title))
                {
                    continue;
                }

                SettingCategory category = SettingsCategories.Resolve(button.title);
                // 原版页签的皮肤文字是一段 html（<img mesh=.../>）；没给图标时直接放标题，去掉 '<' 免得被当成标签。
                button.setSkinTitle(string.IsNullOrEmpty(category.Icon)
                    ? category.DisplayTitle.Replace("<", "")
                    : $"<img mesh=\"{category.Icon}\" width=\"20\" height=\"24\" tx_color />");
            }
        }

        /// <summary>
        /// 原版只在第一次切到某页时才建内容；搜索要跨页判断有没有命中，所以构造完就把所有页建好。
        /// 建页时原版会把 <c>BxOut</c> 的挂载目标切到那一页，建完须还原当前页的可见性。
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
        /// 原版 <c>DsnMem.active</c> 只在值变化时才 <c>SetActive</c> 对应的 GameObject。提前建好的页在行管理器里本来就是"未激活"，
        /// 但建内容（<c>init()</c> 等）会把页的 GameObject 点亮，之后再设一次"未激活"值不变、不会熄灭，
        /// 结果这些页不参与排版却照样画在面板外。这里把"登记为未激活、GameObject 却亮着"的页统一熄掉，让两边重新一致。
        /// </summary>
        static void HideInactiveTabs(UiCFG cfg)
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

        // ================== 每页建好之后 ==================

        /// <summary>
        /// <c>createBoxDesignerContentMain</c> 后置：此时原版条目、页内按钮和 CradleLoader 分区都已画进这一页。
        /// 自定义分类页收起原版"重置"按钮（它只重置原版设置），然后把原版条目与按钮登记进搜索、接管整页显隐。
        /// </summary>
        internal static void OnTabContentCreated(UiCFG cfg, Designer tab, UiCFG.CATEG category)
        {
            if (tab == null)
            {
                return;
            }

            bool custom = SettingsCategories.TryGetCustom(category, out _);
            DesignerRowMem rows = tab.getRowManager();

            if (custom)
            {
                aBtn reset = tab.getBtn("Reset");
                if (reset != null)
                {
                    CLSearchRow.SetVisible(rows.getBlockMemory(reset), false);
                    tab.rowRemakeCheck(force: true);
                }
            }

            SettingsSearchFilter.TabRecorder record = SettingsSearchFilter.OpenTab(tab, SettingsCategories.IdOf(category));

            List<CfgEntry>[] all = cfg.AAEntry;
            if ((uint)category < (uint)all.Length && all[(uint)category] != null)
            {
                foreach (CfgEntry entry in all[(uint)category])
                {
                    if (entry.ElemP == null && entry.ElemMeter == null)
                    {
                        continue;
                    }

                    SettingsSearchFilter.ItemRecorder item = record.AddItem(true, LabelOf(entry), DescriptionOf(entry));
                    record.Remember(item.Blocks, entry.ElemP);
                    record.Remember(item.Blocks, entry.ElemMeter);
                    record.Remember(item.Blocks, entry.ElemMeter?.getCtSetter());
                }
            }

            foreach (KeyValuePair<string, string> extra in extraButtons)
            {
                if (custom && extra.Key == "Reset")
                {
                    continue;
                }

                aBtn button = tab.getBtn(extra.Key);
                if (button == null)
                {
                    continue;
                }

                SettingsSearchFilter.ItemRecorder item = record.AddItem(false, Plain(TX.Get(extra.Value)));
                record.Remember(item.Blocks, button);
            }

            record.TakeOverWholeTab();

            // 搜索进行中才建出来的页（理论上不会发生，所有页在构造时就建好了）要立刻套用当前查询。
            if (SettingsSearchFilter.HasQuery)
            {
                SettingsSearchFilter.Refresh();
            }
        }

        static string LabelOf(CfgEntry entry)
        {
            using STB stb = TX.PopBld();
            entry.getTextContentTo(stb);
            return Plain(stb.ToString());
        }

        /// <summary>与原版 <c>fnShowDesc</c> 默认分支取同一份说明：特殊设置先问 CFGSP，其余查 <c>Config_desc_&lt;key&gt;</c>。</summary>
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

        // ================== 搜索后的页签状态 ==================

        /// <summary>
        /// 过滤之后调用：查询中没有任何命中的页签锁定（灰掉、点不动），查询清空全部解锁。
        /// 当前页被锁时切到第一个可用的页；不经原版的页签回调，以免焦点从搜索框跳走。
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
                    // no_change_binding：只灰掉，不让原版把按钮整个 hide 掉。
                    button.SetLocked(locked, fine_flag: true, no_change_binding: true);
                }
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
        /// <c>ColumnRow.fnSlided</c> 前置：左右键 / LT RT 切页时跳过锁定的页签。返回 false 表示一个可去的页签都没有，原方法不执行。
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

        // ================== 说明框 ==================

        /// <summary><c>UiCFG.getDesc</c> 前置：自定义分类页签获得焦点时，说明框显示分类说明（原版按 <c>Config_category_&lt;key&gt;</c> 查表，自定义分类查不到）。</summary>
        internal static bool TryDescription(UiCFG cfg, out string description)
        {
            description = null;
            string[] keys = cfg.Atab_keys;
            int index = UiCFG.selection_tab_index;
            if (keys == null || index < 0 || index >= keys.Length || !SettingsCategories.IsCustomKey(keys[index]))
            {
                return false;
            }

            description = SettingsCategories.Resolve(keys[index]).DisplayDescription;
            return true;
        }
    }
}
#endif
