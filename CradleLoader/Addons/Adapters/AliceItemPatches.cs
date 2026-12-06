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
            out object __state)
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
            // 有 UseEffect 的扩展物品同样走原版 Use，执行后由 CustomVanillaUse 接着跑 OnUse。
            if (!probe)
            {
                __state = (object)AddonRuntime.BeginCustomVanillaUse(__instance.key, grade)
                    ?? AddonRuntime.BeginNativeItemUse(__instance.key, grade);
            }

            return true;
        }

        [HarmonyPostfix]
        private static void Postfix(int __result, object __state)
        {
            if (__state is CustomVanillaUse)
            {
                AddonRuntime.CompleteCustomVanillaUse(__state, __result);
                return;
            }

            AddonRuntime.CompleteNativeItemUse(__state as NativeItemUseInvocation, __result);
        }
    }

    [HarmonyPatch(typeof(NelItem), nameof(NelItem.useable), MethodType.Getter)]
    internal static class Patch_NelItem_Useable_Addons
    {
        [HarmonyPostfix]
        private static void Postfix(NelItem __instance, ref bool __result)
        {
            // 杖是装备；食物和宝箱不强制可用，保留原版的判断。
            if (!__result && __instance != null && !__instance.is_cane && !__instance.is_food && !__instance.is_reelmbox
                && AddonRuntime.IsCustomNativeItem(__instance.key))
            {
                __result = true;
            }
        }
    }

    // 原版物品只有 VALUE、VALUE2、VALUE3 三个数值，扩展物品每个效果一个。这里返回新数组，不改原版共用的缓冲。
    [HarmonyPatch(typeof(NelItem), "BufSetFloat")]
    internal static class Patch_NelItem_BufSetFloat_Addons
    {
        [HarmonyPostfix]
        private static void Postfix(NelItem __instance, int grade, ref NelItem.ValMemo[] __result)
        {
            if (__instance == null || !AliceItemCatalogAdapter.TryGetUseNumbers(__instance.key, out float[] numbers) || numbers.Length <= 3)
            {
                return;
            }

            float mul = __instance.getGradeMultiply(grade);
            var buffer = new NelItem.ValMemo[numbers.Length];
            for (int i = 0; i < numbers.Length; i++)
            {
                buffer[i] = new NelItem.ValMemo(numbers[i], mul);
            }

            __result = buffer;
        }
    }

    [HarmonyPatch(typeof(NelItem), "BufSet")]
    internal static class Patch_NelItem_BufSet_Addons
    {
        [HarmonyPostfix]
        private static void Postfix(NelItem I, NelItem.GrdVariation Gvr, bool _consider_haniwa, ref NelItem.ValMemoS[] __result)
        {
            if (I == null || !AliceItemCatalogAdapter.TryGetUseNumbers(I.key, out float[] numbers) || numbers.Length <= 3)
            {
                return;
            }

            var buffer = new NelItem.ValMemoS[numbers.Length];
            for (int i = 0; i < numbers.Length; i++)
            {
                buffer[i] = new NelItem.ValMemoS(numbers[i], Gvr, _consider_haniwa);
            }

            __result = buffer;
        }
    }
}
