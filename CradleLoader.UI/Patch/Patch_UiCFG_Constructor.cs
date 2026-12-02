using HarmonyLib;
using nel;
using CradleLoader.Settings;
using XX;

namespace CradleLoader.Patch
{
    /// <summary>
    /// 把 CradleLoader 的设置项渲染挂进原版设置界面，通过改写构造函数的 <c>ref</c> 参数
    /// <c>_FnDesignerCreateAfter</c>（原版扩展口）实现，链式调用而非替换，且排在原委托之前。
    /// 0.29 只有主设置页，全部分区追加在 <c>MAIN</c> 页尾；0.30 起每个分类页建好时追加属于该分类的分区，
    /// 自定义分类的建页与页签见 <see cref="Patch_UiCFG_Constructor_Categories"/>。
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
            CLSettingsScreen.BeginScreen();

#if AIC_030_OR_GREATER
            SettingsTabs.BeforeConstruct();
            _FnDesignerCreateAfter = (Designer tab, UiCFG.CATEG category) =>
            {
                string key = SettingsCategories.IdOf(category);
                CLSettingsScreen.Append(__instance, SettingsCategories.GroupsIn(key), key);
                original?.Invoke(tab, category);
            };
#else
            _FnDesignerCreateAfter = (Designer tab, string key) =>
            {
                if (key == UiCFG.tab_main)
                {
                    CLSettingsScreen.Append(__instance, CLAPI.Settings.Groups, null);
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

        /// <summary>设置项已画完，登记表是新鲜的，可以摆出搜索框了。</summary>
        static void Postfix(UiCFG __instance, UiBoxDesigner _Bx, bool _is_title)
        {
#if AIC_030_OR_GREATER
            SettingsTabs.AfterConstruct(__instance);
#endif

            // 条件须与 Prefix 一致，否则缩了面板却不摆搜索框会留白。
            if (SettingsSearchWindow.Wanted(_is_title))
            {
                SettingsSearchWindow.ShowUnder(_Bx);
            }
        }
    }
}
