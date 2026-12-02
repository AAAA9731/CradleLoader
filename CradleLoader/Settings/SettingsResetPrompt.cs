#if AIC_030_OR_GREATER
using System;
using System.Linq;
using CradleLoader.Localization;
using nel;
using XX;

namespace CradleLoader.Settings
{
    /// <summary>
    /// 0.30 设置界面的"恢复初始设置"弹窗：原版右侧的勾选项（普通设置 / 特殊设置 / 隐藏的特殊设置）之后追加
    /// "CradleLoader 设置"和"模组设置"两项。确认时按左侧"仅此页 / 全部页"的范围把勾选的那类设置项恢复默认值；
    /// 与原版一样只改内存里的值，退出设置界面时点"取消"会整体回滚（<see cref="SettingsStore.Revert"/>）。
    /// 补丁在 CradleLoader.UI 的 <c>Patch_UiCFG_ResetPrompt</c>。
    /// </summary>
    internal static class SettingsResetPrompt
    {
        /// <summary>原版一个勾选项占的高度：<c>h = 28</c> + <c>margin_h = 10</c>。</summary>
        const float RowHeight = 38f;

        /// <summary>追加的勾选项个数。</summary>
        const int ExtraRows = 2;

        /// <summary>追加的两个勾选项位于勾选组末尾（见 <see cref="ExtendKeys"/>），下标由勾选组总数推出。</summary>
        static int LoaderIndexOf(BtnContainer<aBtn> checks) => checks.Length - ExtraRows;

        static int ModsIndexOf(BtnContainer<aBtn> checks) => checks.Length - 1;

        /// <summary>
        /// 两项是否真的追加上了：<c>initResetPrompt</c> 的 transpiler 失败时勾选组仍是原版那几项，
        /// 这时按末尾倒推下标会指到原版勾选项上，必须整体跳过。
        /// </summary>
        static bool keysExtended;

        /// <summary>transpiler 调用：在原版勾选项文字数组后面接上两项。</summary>
        internal static string[] ExtendKeys(string[] keys)
        {
            keys ??= [];
            keysExtended = true;
            return
            [
                .. keys,
                CLAPI.Localization.Text(CLStrings.ResetLoader),
                CLAPI.Localization.Text(CLStrings.ResetMods),
            ];
        }

        /// <summary>transpiler 调用：弹窗高度加上追加的两行。</summary>
        internal static float Height(float vanilla) => vanilla + ExtraRows * RowHeight;

        /// <summary>
        /// <c>initResetPrompt</c> 后置（每次打开弹窗都会调）：没有对应分区的项锁住并取消勾选；
        /// 手柄导航补上——原版"重置"按钮向上直接连到它自己的最后一项，会跳过追加的两项。
        /// </summary>
        internal static void AfterOpen(UiCFG cfg)
        {
            BtnContainer<aBtn> checks = cfg.BConResetChecks;
            if (!keysExtended || checks == null || checks.Length < ExtraRows)
            {
                return;
            }

            int loaderIndex = LoaderIndexOf(checks);
            int modsIndex = ModsIndexOf(checks);
            LockIfEmpty(checks, loaderIndex, CLAPI.Settings.Groups.Any(g => g.IsLoaderGroup));
            LockIfEmpty(checks, modsIndex, CLAPI.Settings.Groups.Any(g => !g.IsLoaderGroup));

            aBtn last = checks.Get(modsIndex);
            BtnContainer<aBtn> buttons = cfg.BConResetU;
            if (buttons != null && buttons.Length >= 2 && cfg.BConResetTab != null)
            {
                buttons.Get(1).setNaviT(last, reversible: true, important: true);
                last.setNaviL(cfg.BConResetTab.Get(1), reversible: false, important: true)
                    .setNaviR(cfg.BConResetTab.Get(1), reversible: false, important: true);
                checks.Get(loaderIndex).setNaviL(cfg.BConResetTab.Get(1), reversible: false, important: true)
                    .setNaviR(cfg.BConResetTab.Get(1), reversible: false, important: true);
            }
        }

        static void LockIfEmpty(BtnContainer<aBtn> checks, int index, bool hasGroups)
        {
            aBtn check = checks.Get(index);
            if (check == null || check.isLocked() == !hasGroups)
            {
                return;
            }

            if (!hasGroups && check.isChecked())
            {
                check.SetChecked(f: false);
            }

            check.SetLocked(!hasGroups);
        }

        /// <summary><c>fnClickResetPrompt</c> 前置：按下"重置"时，在原版处理之前重置勾选的 CradleLoader / 模组设置。</summary>
        internal static void OnSubmit(UiCFG cfg)
        {
            BtnContainer<aBtn> checks = cfg.BConResetChecks;
            if (!keysExtended || checks == null || checks.Length < ExtraRows)
            {
                return;
            }

            bool loader = IsChecked(checks, LoaderIndexOf(checks));
            bool mods = IsChecked(checks, ModsIndexOf(checks));
            if (!loader && !mods)
            {
                return;
            }

            // 左侧单选：0 = 仅此页，1 = 全部页。
            bool allTabs = cfg.BConResetTab != null && cfg.BConResetTab.getValue() == 1;
            string currentKey = null;
            if (!allTabs)
            {
                string[] keys = cfg.Atab_keys;
                int index = UiCFG.selection_tab_index;
                currentKey = keys != null && index >= 0 && index < keys.Length ? keys[index] : null;
            }

            int changed = 0;
            foreach (SettingGroup group in CLAPI.Settings.Groups)
            {
                if (!allTabs && group.Category != currentKey)
                {
                    continue;
                }

                if (group.IsLoaderGroup ? !loader : !mods)
                {
                    continue;
                }

                foreach (ValueSettingDefinition setting in group.Settings.OfType<ValueSettingDefinition>())
                {
                    if (Equals(setting.BoxedValue, setting.DefaultValue))
                    {
                        continue;
                    }

                    try
                    {
                        setting.BoxedValue = setting.DefaultValue;
                        changed++;
                    }
                    catch (Exception e)
                    {
                        Plugin.Logger.LogWarning($"[CradleLoader.Settings] Failed to reset {setting.RowKey}: {e.Message}");
                    }
                }
            }

            CLSettingsScreen.Sync(cfg);
            Plugin.Logger.LogInfo(
                $"[CradleLoader.Settings] Reset {changed} setting(s) to default ({(loader ? "loader" : "")}{(loader && mods ? " + " : "")}{(mods ? "mods" : "")}, {(allTabs ? "all tabs" : "tab " + currentKey)}).");
        }

        static bool IsChecked(BtnContainer<aBtn> checks, int index)
        {
            aBtn check = checks.Get(index);
            return check != null && !check.isLocked() && check.isChecked();
        }
    }
}
#endif
