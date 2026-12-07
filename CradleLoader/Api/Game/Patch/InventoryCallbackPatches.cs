using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using nel;
using CradleLoader.API;

namespace CradleLoader.API.Patch
{
    /// <summary>
    /// Patches the <c>Add</c> with <c>out IRow</c>: it does the real work, the 5-parameter overload just forwards to it, and vanilla code such as food spoiling, taking out linked items
    /// and lunch cooking calls it directly. <c>__result</c> is the count actually added; with <c>execute == false</c> it is only a dry run and does not count.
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
    /// Ignores <c>__result</c> and uses the difference in <c>getCount</c> before and after as the change: so with partial removal, or when the game routes removal through another path internally,
    /// the reported count is still what was really removed.
    /// </summary>
#if AIC_030_OR_GREATER
    // 0.30 added the prefer_unlink_row parameter.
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

    /// <summary>Entry for transfers between Storages, published as its own event so it is not misreported as an unrelated add + remove; <c>__result</c> of 0 means nothing was transferred. The parameter name <c>Dest</c> must match the game's signature, or Harmony throws "Parameter not found" on injection.</summary>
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
    /// <c>ItemStorage.clearAllItems(int)</c> is the only way to clear a storage: everyone who clears goes through it,
    /// so <c>StorageCleared</c> is published here in one place. The prefix records whether it was non-empty before clearing, and the postfix decides from that whether to publish.
    /// </summary>
    [HarmonyPatch(typeof(ItemStorage), nameof(ItemStorage.clearAllItems), new[] { typeof(int) })]
    internal static class Patch_ItemStorage_clearAllItems_Callbacks
    {
        [HarmonyPrefix]
        // Zero rows or nothing in the row list both count as empty; reads the item row list itself rather than UI button count, which does not exist when not shown.
        static void Prefix(ItemStorage __instance, out bool __state)
            => __state = __instance.row_max > 0 && __instance.ARow != null && __instance.ARow.Count > 0;

        [HarmonyPostfix]
        static void Postfix(ItemStorage __instance, int _max, bool __state)
        {
            // Already empty does not count as cleared; whole clears during a new game/load world rebuild are not published either (that is changing worlds, not someone clearing things).
            if (!__state || GameStateWatch.Rebuilding || Patch_ItemStorage_Overwrite_SuppressCleared.Active)
            {
                return;
            }

            GameCallbackChannels.StorageCleared.Publish(() => new StorageClearedEventArgs(__instance, __instance.row_max));
        }
    }

    /// <summary>
    /// <c>copyFrom</c> / <c>readBinaryFrom</c> internally <c>clearAllItems</c> and then write everything, which is "overwrite with other contents", not a clear,
    /// so <c>Cleared</c> is not published during them. Overloads are collected by name: the two versions of <c>readBinaryFrom</c> have different parameter lists.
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

    /// <summary>Entry for the player's "obtained" record; separate from whether a Storage actually gained the item, so each has its own patch.</summary>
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

    /// <summary><c>NelItemManager.dropManual</c> is the entry for spawning drops on the map.</summary>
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
    /// The only entry for using an item (menu, shortcut bar and event scripts all go through it); <c>__result</c> is the result code, 0 means nothing happened.
    /// Availability probes while building menus pass no <c>Usr</c> (the encyclopedia also passes <c>Pr == null</c>); such probes are not uses, so only real uses with both <c>Pr</c> and <c>Usr</c> are reported.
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
