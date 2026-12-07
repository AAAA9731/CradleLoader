using HarmonyLib;
using nel.gm;

namespace CradleLoader.EscMenu.Patch
{
    /// <summary>
    /// Vanilla hard-codes the game menu's category cache array AGmcCache to 11 slots by CATEG; custom category values are allocated by <see cref="CLAPI.Enums"/> from 12,
    /// so it must grow to the extended capacity, or writes indexed by CATEG in Patch_UiGameMenu_appearCategory go out of bounds.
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
