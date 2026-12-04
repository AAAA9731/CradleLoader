using HarmonyLib;
using nel;
using CradleLoader.Addons.Runtime;

namespace CradleLoader.Addons.Adapters
{
    [HarmonyPatch(typeof(NelItem), nameof(NelItem.readItemScript))]
    internal static class Patch_NelItem_ReadItemScript_Addons
    {
        [HarmonyPostfix]
        private static void Postfix() => AddonRuntime.TryInstallGameAdapter();
    }

    [HarmonyPatch(typeof(NelItem), nameof(NelItem.Use))]
    internal static class Patch_NelItem_Use_Addons
    {
        [HarmonyPrefix]
        private static bool Prefix(
            NelItem __instance,
            int grade,
            PR Pr,
            NelItem.IItemUser Usr,
            ref int __result,
            out NativeItemUseInvocation __state)
        {
            __state = null;
            if (__instance == null)
            {
                return true;
            }

            // 菜单探测可用性时不传 Usr（UiItemManageBox、UseItemSelector），图鉴传 Pr == null（UiFieldGuide）；两者都非 null 才是实际使用。
            bool probe = Pr == null || Usr == null;
            if (AddonRuntime.TryExecuteCustomItem(__instance.key, grade, probe, out int customResult))
            {
                __result = customResult;
                return false;
            }

            // 探测时原版照常执行，挂在原版物品上的 Overlay 只在实际使用时执行。
            if (!probe)
            {
                __state = AddonRuntime.BeginNativeItemUse(__instance.key, grade);
            }

            return true;
        }

        [HarmonyPostfix]
        private static void Postfix(int __result, NativeItemUseInvocation __state) =>
            AddonRuntime.CompleteNativeItemUse(__state, __result);
    }

    [HarmonyPatch(typeof(NelItem), "get_useable")]
    internal static class Patch_NelItem_Useable_Addons
    {
        [HarmonyPostfix]
        private static void Postfix(NelItem __instance, ref bool __result)
        {
            if (!__result && __instance != null && AddonRuntime.IsCustomNativeItem(__instance.key))
            {
                __result = true;
            }
        }
    }
}
