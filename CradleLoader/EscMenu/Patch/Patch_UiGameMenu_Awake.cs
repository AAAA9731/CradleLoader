using HarmonyLib;
using nel.gm;

namespace CradleLoader.EscMenu.Patch
{
    /// <summary>
    /// 游戏菜单的分类缓存数组 AGmcCache 原版按 CATEG 写死 11 格；自定义分类的值由 <see cref="CLAPI.Enums"/> 从 12 起分配，
    /// 须放大到扩展后的容量，否则 Patch_UiGameMenu_appearCategory 里按 CATEG 下标写入会越界。
    /// </summary>
    [HarmonyPatch(typeof(UiGameMenu), nameof(UiGameMenu.Awake))]
    internal static class Patch_UiGameMenu_Awake
    {
        [HarmonyPostfix]
        static void Postfix(UiGameMenu __instance)
        {
            GameMenuCategories.CategoryValues.EnsureCapacity(ref __instance.AGmcCache);
        }
    }
}
