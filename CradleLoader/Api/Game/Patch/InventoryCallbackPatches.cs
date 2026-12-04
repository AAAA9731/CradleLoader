using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using nel;
using CradleLoader.API;

namespace CradleLoader.API.Patch
{
    /// <summary>
    /// 打带 <c>out IRow</c> 的那个 <c>Add</c>：它是真正干活的方法，5 参数重载只是转发给它，而料理变质、取出连接物品、
    /// 午餐做菜等原版代码会直接调它。<c>__result</c> 是实际加入数量，<c>execute == false</c> 时只是预演不算发生。
    /// </summary>
    [HarmonyPatch(typeof(ItemStorage), nameof(ItemStorage.Add),
        new[] { typeof(NelItem), typeof(int), typeof(int), typeof(ItemStorage.IRow), typeof(bool), typeof(bool) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal, ArgumentType.Normal })]
    internal static class Patch_ItemStorage_Add_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(ItemStorage __instance, NelItem Itm, int grade, bool execute, int __result)
        {
            if (!execute || __result == 0)
            {
                return;
            }

            GameCallbackChannels.ItemAdded.Publish(() => new InventoryChangedEventArgs(__instance, Itm, __result, grade));
        }
    }

    /// <summary>
    /// 不看 <c>__result</c>，改用前后 <c>getCount</c> 的差值当变化量：这样部分扣除、或游戏内部改走别的扣减路径时，
    /// 报出去的数量都还是真实少掉的那些。
    /// </summary>
#if AIC_030_OR_GREATER
    // 0.30 新增 prefer_unlink_row 参数。
    [HarmonyPatch(typeof(ItemStorage), nameof(ItemStorage.Reduce),
        new[] { typeof(NelItem), typeof(int), typeof(int), typeof(bool), typeof(bool) })]
#else
    [HarmonyPatch(typeof(ItemStorage), nameof(ItemStorage.Reduce),
        new[] { typeof(NelItem), typeof(int), typeof(int), typeof(bool) })]
#endif
    internal static class Patch_ItemStorage_Reduce_Callbacks
    {
        [HarmonyPrefix]
        static void Prefix(ItemStorage __instance, NelItem Itm, int grade, out int __state)
            => __state = __instance.getCount(Itm, grade);

        [HarmonyPostfix]
        static void Postfix(ItemStorage __instance, NelItem Itm, int grade, int __state)
        {
            int removed = __state - __instance.getCount(Itm, grade);
            if (removed <= 0)
            {
                return;
            }

            GameCallbackChannels.ItemRemoved.Publish(() => new InventoryChangedEventArgs(__instance, Itm, removed, grade));
        }
    }

    /// <summary>Storage 间转移入口，单独发事件避免误报为无关的增加+减少；<c>__result</c> 为 0 表示未转移。形参名 <c>Dest</c> 必须与游戏签名一致，否则 Harmony 注入时会抛 "Parameter not found"。</summary>
    [HarmonyPatch(typeof(ItemStorage), nameof(ItemStorage.tranferItems))]
    internal static class Patch_ItemStorage_tranferItems_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(ItemStorage __instance, ItemStorage Dest, int __result)
        {
            if (__result == 0)
            {
                return;
            }

            GameCallbackChannels.ItemsTransferred.Publish(() => new ItemsTransferredEventArgs(__instance, Dest));
        }
    }

    /// <summary>
    /// 清空存储的唯一入口 <c>ItemStorage.clearAllItems(int)</c>：谁清空都走这里，
    /// 所以 <c>StorageCleared</c> 在这一处统一发布。Prefix 记下清空前是否非空，Postfix 据此决定发不发。
    /// </summary>
    [HarmonyPatch(typeof(ItemStorage), nameof(ItemStorage.clearAllItems), new[] { typeof(int) })]
    internal static class Patch_ItemStorage_clearAllItems_Callbacks
    {
        [HarmonyPrefix]
        // 行数为 0 或行列表里没有东西都算空；读物品行列表本身而非 UI 按钮数量，后者不在界面显示时不存在。
        static void Prefix(ItemStorage __instance, out bool __state)
            => __state = __instance.row_max > 0 && __instance.ARow != null && __instance.ARow.Count > 0;

        [HarmonyPostfix]
        static void Postfix(ItemStorage __instance, int _max, bool __state)
        {
            // 本来就是空的不算清空；新游戏/读档重建世界期间的整体清空也不发（那是换世界，不是有人清掉了东西）。
            if (!__state || GameStateWatch.Rebuilding || Patch_ItemStorage_Overwrite_SuppressCleared.Active)
            {
                return;
            }

            GameCallbackChannels.StorageCleared.Publish(() => new StorageClearedEventArgs(__instance, __instance.row_max));
        }
    }

    /// <summary>
    /// <c>copyFrom</c> / <c>readBinaryFrom</c> 内部先 <c>clearAllItems</c> 再整体写入，是"覆盖成另一份内容"而不是清空，
    /// 这期间不发 <c>Cleared</c>。按名字收集重载：两个版本的 <c>readBinaryFrom</c> 参数表不同。
    /// </summary>
    [HarmonyPatch]
    internal static class Patch_ItemStorage_Overwrite_SuppressCleared
    {
        static int depth;

        internal static bool Active => depth > 0;

        static IEnumerable<MethodBase> TargetMethods()
            => WriteTargets.Declared(typeof(ItemStorage), nameof(ItemStorage.copyFrom), nameof(ItemStorage.readBinaryFrom));

        [HarmonyPrefix]
        static void Prefix() => depth++;

        [HarmonyFinalizer]
        static void Finalizer() => depth--;
    }

    /// <summary>玩家"获得记录"入口；与 Storage 是否真的增加物品是两件事，各打各的补丁。</summary>
    [HarmonyPatch(typeof(NelItemManager), nameof(NelItemManager.getItem),
        new[] { typeof(NelItem), typeof(int), typeof(int), typeof(bool), typeof(bool), typeof(bool), typeof(bool) })]
    internal static class Patch_NelItemManager_getItem_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(NelItem Itm, int grade, int __result)
        {
            if (__result != 0)
            {
                GameCallbackChannels.ItemObtained.Publish(() => new ItemObtainedEventArgs(Itm, __result, grade));
            }
        }
    }

    /// <summary><c>NelItemManager.dropManual</c> 是地图上生成掉落物的入口。</summary>
    [HarmonyPatch(typeof(NelItemManager), nameof(NelItemManager.dropManual))]
    internal static class Patch_NelItemManager_dropManual_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(NelItem Itm, int count, int grade, float mapx, float mapy, NelItemManager.NelItemDrop __result)
        {
            if (__result == null)
            {
                return;
            }

            GameCallbackChannels.DropCreated.Publish(
                () => new DropCreatedEventArgs(__result, Itm, count, grade, new UnityEngine.Vector2(mapx, mapy)));
        }
    }

    /// <summary>
    /// 物品使用的唯一入口（菜单/快捷栏/事件脚本均经此）；<c>__result</c> 为结果码，0 表示未发生任何效果。
    /// 菜单构建时探测可用性不传 <c>Usr</c>（图鉴还传 <c>Pr == null</c>），这种探测不算使用，只报告 <c>Pr</c>、<c>Usr</c> 都在的真实使用。
    /// </summary>
    [HarmonyPatch(typeof(NelItem), nameof(NelItem.Use))]
    internal static class Patch_NelItem_Use_Callbacks
    {
        [HarmonyPostfix]
        static void Postfix(NelItem __instance, int grade, PR Pr, NelItem.IItemUser Usr, int __result)
        {
            if (__result != 0 && Pr != null && Usr != null)
            {
                GameCallbackChannels.ItemUsed.Publish(() => new ItemUsedEventArgs(__instance, grade, __result));
            }
        }
    }
}
