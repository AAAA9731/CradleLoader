#if AIC_030_OR_GREATER
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using nel;
using XX;

namespace CradleLoader.Settings.UI
{
    /// <summary>
    /// 0.30 起原版设置界面（<c>UiCFG</c>）按 <c>UiCFG.CATEG</c> 分页。这里集中放 CradleLoader 对分页的接入：
    /// 所有分类页一次建好以便跨页搜索、原版条目与页内按钮登记进搜索（不匹配时划去）、整页无命中时禁用页签。
    /// 模组的设置项不进分类页，在模组设置页里（<see cref="ModSettingsPage"/>）。补丁在 <c>Patch_UiCFG_Tabs</c>。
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

        // ================== 构造前后 ==================

        /// <summary>构造函数后置：把还没建的分类页全部建好。</summary>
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

        /// <summary>界面拆掉时松开引用。</summary>
        internal static void Forget(UiCFG cfg)
        {
            if (ReferenceEquals(Current, cfg))
            {
                Current = null;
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

        // ================== 每页建好之后 ==================

        /// <summary>
        /// <c>createBoxDesignerContentMain</c> 后置：此时原版条目和页内按钮都已画进这一页，把它们登记进搜索。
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

            // 搜索进行中才建出来的页（理论上不会发生，所有页在构造时就建好了）要立刻套用当前查询。
            if (SettingsSearchFilter.HasQuery)
            {
                SettingsSearchFilter.Refresh();
            }
        }

        /// <summary>原版条目标签的富文本，与原版画标签时取的是同一份。</summary>
        static string MarkupOf(CfgEntry entry)
        {
            using STB stb = TX.PopBld();
            entry.getTextContentTo(stb);
            return stb.ToString();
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
        /// 当前页被锁时切到第一个可用的页；不经原版的页签回调，以免焦点从搜索框跳走。停在模组设置页时不切，免得把页换掉。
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
    }
}
#endif
