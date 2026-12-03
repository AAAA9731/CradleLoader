using System;
using HarmonyLib;
using nel;
using CradleLoader.Settings;
using XX;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// 把模组设置页挂进原版设置界面：改写构造函数的 <c>ref</c> 参数 <c>_FnDesignerCreateAfter</c>（原版扩展口），
    /// 第一页（0.29 的 <c>MAIN</c>，0.30 的 <c>general</c>）建好时在页尾加"模组设置"按钮；链式调用而非替换，且排在原委托之前，
    /// 所以游戏内菜单追加的"退出游戏"仍在最后。页本身在构造完成后建，见 <see cref="ModSettingsPage"/>。
    /// </summary>
#if AIC_030_OR_GREATER
    [HarmonyPatch(typeof(UiCFG), MethodType.Constructor,
        typeof(UiBoxDesignerFamily), typeof(UiBoxDesigner), typeof(UiBoxDesigner), typeof(Designer), typeof(bool), typeof(bool),
        typeof(UiCFG.FnCfgTabCreateAfter), typeof(bool))]
#else
    [HarmonyPatch(typeof(UiCFG), MethodType.Constructor,
        typeof(UiBoxDesigner), typeof(UiBoxDesigner), typeof(Designer), typeof(bool), typeof(bool),
        typeof(UiCFG.FnCfgTabCreateAfter), typeof(bool))]
#endif
    internal static class Patch_UiCFG_Constructor
    {
        static void Prefix(UiCFG __instance, UiBoxDesigner _Bx, bool _is_title,
                           ref UiCFG.FnCfgTabCreateAfter _FnDesignerCreateAfter)
        {
            UiCFG.FnCfgTabCreateAfter original = _FnDesignerCreateAfter;
            CLSettingsScreen.BeginScreen(__instance);
            ModSettingsPage.Forget(null);

#if AIC_030_OR_GREATER
            _FnDesignerCreateAfter = (Designer tab, UiCFG.CATEG category) =>
            {
                if (category == UiCFG.CATEG.general)
                {
                    AddOpenButton(__instance, tab, category.ToString());
                }

                original?.Invoke(tab, category);
            };
#else
            _FnDesignerCreateAfter = (Designer tab, string key) =>
            {
                if (key == UiCFG.tab_main)
                {
                    AddOpenButton(__instance, tab, null);
                }

                original?.Invoke(tab, key);
            };
#endif

            // 此刻的值即"取消"要回滚到的基准。
            SettingsStore.Snapshot();

            // 必须在构造函数用 BxOut.use_h 定高之前缩面板，否则滚动区不会跟着缩。
            if (SettingsSearchWindow.Wanted(_is_title))
            {
                SettingsSearchWindow.ShrinkPanel(_Bx);
            }
        }

        static void AddOpenButton(UiCFG cfg, Designer tab, string key)
        {
            try
            {
                ModSettingsPage.AddOpenButton(cfg, tab, key);
            }
            catch (Exception e)
            {
                CLAPI.Errors.Report(e, "adding the mod settings button");
            }
        }

        /// <summary>所有页都已建好：建出模组设置页；登记表是新鲜的，可以摆出搜索框了。</summary>
        static void Postfix(UiCFG __instance, UiBoxDesigner _Bx, bool _is_title)
        {
#if AIC_030_OR_GREATER
            SettingsTabs.AfterConstruct(__instance);
#endif

            try
            {
                ModSettingsPage.Build(__instance);
            }
            catch (Exception e)
            {
                // 页建崩了不能连累整个设置界面，最坏结果是"模组设置"按钮点了没反应。
                ModSettingsPage.Forget(null);
                CLAPI.Errors.Report(e, "building the mod settings page");
            }

            // 条件须与 Prefix 一致，否则缩了面板却不摆搜索框会留白。
            if (SettingsSearchWindow.Wanted(_is_title))
            {
                SettingsSearchWindow.ShowUnder(_Bx);
            }
        }
    }
}
