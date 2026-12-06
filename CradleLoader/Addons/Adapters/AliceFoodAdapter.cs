using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using m2d;
using nel;
using PixelLiner.PixelLinerLib;
using UnityEngine;
using CradleLoader.Addons.Definitions;
using CradleLoader.Addons.Runtime;

namespace CradleLoader.Addons.Adapters
{
    /// <summary>
    /// 扩展食物：登记时建一个替身配方（<c>RCP.Recipe</c>）和一份 <c>RecipeDish</c>，挂到物品的 <c>RecipeInfo.DishInfo</c> 上，不加入配方表。
    /// 饱腹度和效果来自定义；玩家吃下或喝下后调用 <c>IFoodBehavior.OnEat</c>。
    /// </summary>
    internal static class AliceFoodAdapter
    {
        private const string SynthPrefix = "cl_food_";

        // 扩展食物的保留 recipe_id：最高位为 1，低 30 位是 item key 的 FNV-1a 哈希。原版 dish_id 从 0 递增，到不了这个范围。
        private const uint ReservedBase = 0x40000000u;

        private const uint Mask30 = 0x3FFFFFFFu;

        private static readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

        private static readonly Dictionary<uint, Entry> byId = new Dictionary<uint, Entry>();

        private static bool collisionReported;

        /// <summary>玩家吃下或喝下扩展食物的次数（不论定义有没有行为）。</summary>
        internal static int Eaten { get; private set; }

        /// <summary>登记食物时建的隐藏物品 key（<paramref name="itemKey"/> 是食物的原版 key）。</summary>
        internal static string HiddenKeyOf(string itemKey) => "Recipe_" + SynthPrefix + itemKey;

        /// <summary>
        /// 登记扩展食物：建替身配方和菜，设为物品的 RecipeInfo，分类为 FOOD（喝的加 WATER）。
        /// 同一个 key 再次登记时替换旧的登记，保留 recipe_id。调用方先清掉 Use 数值。
        /// </summary>
        internal static void Register(NelItem item, ItemDefinition definition)
        {
            ItemFoodInfo food = definition.Food ?? throw new ArgumentException("Addons item " + definition.Id + " has no food info.", nameof(definition));
            string synthKey = SynthPrefix + item.key;
            uint reservedId = entries.TryGetValue(item.key, out Entry old) ? old.ReservedId : AllocateId(item.key);

            // 替身配方不加入 RCP 的配方表，配方书里看不到它。Completion 指向物品本身，显示名取物品名。
            var rcp = new RCP.Recipe(synthKey)
            {
                is_water = food.Drink,
                edible_in_battle = food.Drink || food.EdibleInBattle,
                do_not_rotting = !food.Rots,
                cost_reduce_ratio = food.DigestRate,
                Completion = item,
            };
            var dh = new RCP.RecipeDish().Create(rcp);
            dh.addCostInCreating("<CL>", food.Fullness);
            dh.finalizeDish();

            // 效果等级 -100 到 100 换成 OEffect 的 x（-1 到 1），y 为 1。不调用 finalizeDishEffect，它在 0.29 和 0.30 的签名不同。
            foreach (KeyValuePair<string, int> effect in food.Effects)
            {
                var ef = (RCP.RPI_EFFECT)Enum.Parse(typeof(RCP.RPI_EFFECT), effect.Key);
                dh.OEffect[ef] = new Vector2(Mathf.Clamp(effect.Value / 100f, -1f, 1f), 1f);
            }
            dh.ItemData = item;
            dh.calced_grade = 0;
            dh.price = item.price;

            item.category = food.Drink ? (NelItem.CATEG.FOOD | NelItem.CATEG.WATER) : NelItem.CATEG.FOOD;
            item.RecipeInfo = new RCP.RecipeItemInfo(item, dh);
            item.max_grade_enpower = 1f;
            item.max_price_enpower = 1f;

            // 商店结账（NelItemManager.confirmStoreCheckout）和食堂商店（UiLunchStore）会调用 RCP.Recipe.RecipeItem.touchObtainCount()，物品不存在时空引用。
            // 这里补一个隐藏物品，分类 OTHER，is_recipe 为假。
            string hiddenKey = HiddenKeyOf(item.key);
            NelItem.CreateItemEntry(hiddenKey, new NelItem(hiddenKey, 0, 0, 1) { category = NelItem.CATEG.OTHER }, ushort.MaxValue, no_error: true);

            var entry = new Entry(item.key, definition, dh, reservedId, synthKey);
            entries[item.key] = entry;
            byId[reservedId] = entry;
        }

        /// <summary>物品不是扩展食物时调用，移除登记。</summary>
        internal static void Unregister(string key)
        {
            if (key != null && entries.TryGetValue(key, out Entry entry))
            {
                entries.Remove(key);
                if (byId.TryGetValue(entry.ReservedId, out Entry owner) && owner == entry)
                {
                    byId.Remove(entry.ReservedId);
                }
            }
        }

        /// <summary>按物品的原版 key 取扩展食物的菜。</summary>
        internal static bool TryGet(string key, out RCP.RecipeDish dish)
        {
            dish = null;
            if (key != null && entries.TryGetValue(key, out Entry entry))
            {
                dish = entry.Dish;
            }
            return dish != null;
        }

        /// <summary>菜是当前已登记的扩展食物的菜时返回 true；被替换掉的旧菜不算。</summary>
        private static bool TryGetOwner(RCP.RecipeDish dh, out Entry entry)
        {
            entry = null;
            return dh != null && dh.ItemData != null && entries.TryGetValue(dh.ItemData.key, out entry) && entry.Dish == dh;
        }

        private static bool TryGetById(uint id, out Entry entry) => byId.TryGetValue(id, out entry);

        /// <summary>胃是玩家的胃（NelItemManager.StmNoel），不是临时胃。</summary>
        private static bool IsPlayerStomach(Stomach stomach) =>
            stomach != null && stomach == (M2DBase.Instance as NelM2DBase)?.IMNG?.StmNoel;

        /// <summary>
        /// 分配保留 id。哈希撞上别的扩展食物时顺延到下一个空位，只报告第一次撞车。
        /// 存档里存的是 id；撞车的两个食物换了登记顺序，它们的 id 会互换。
        /// </summary>
        private static uint AllocateId(string key)
        {
            uint slot = Hash30(key);
            bool collided = false;
            while (IsTakenByOther(ReservedBase | slot, key))
            {
                collided = true;
                slot = (slot + 1u) & Mask30;
            }

            if (collided && !collisionReported)
            {
                collisionReported = true;
                AddonDiagnostics.Report(
                    new InvalidOperationException("Reserved recipe id of Addons food '" + key + "' collides with another food; moved to id " + (ReservedBase | slot) + "."),
                    "allocating reserved ids of Addons food");
            }
            return ReservedBase | slot;
        }

        private static bool IsTakenByOther(uint id, string key) =>
            byId.TryGetValue(id, out Entry owner) && owner.Key != key;

        /// <summary>FNV-1a（32 位），取低 30 位。</summary>
        private static uint Hash30(string key)
        {
            unchecked
            {
                uint hash = 2166136261u;
                foreach (char c in key)
                {
                    hash ^= c;
                    hash *= 16777619u;
                }
                return hash & Mask30;
            }
        }

        /// <summary>吃下或喝下一份扩展食物：计数，并在定义有行为时调用 OnEat。amount 是吃进胃里的比例（0 到 1）。</summary>
        private static void NotifyEaten(Entry entry, float amount)
        {
            Eaten++;
            ItemDefinition definition = entry.Definition;
            if (definition.BehaviorType == null)
            {
                return;
            }

            try
            {
                var behavior = AddonRuntime.Catalog?.CreateBehavior(definition) as IFoodBehavior;
                behavior?.OnEat(new FoodEaten(definition.Id, amount, definition.Food.Drink));
            }
            catch (Exception ex)
            {
                AddonDiagnostics.Report(ex, "running OnEat of Addons food " + definition.Id);
            }
        }

        private sealed class Entry
        {
            internal Entry(string key, ItemDefinition definition, RCP.RecipeDish dish, uint reservedId, string synthKey)
            {
                Key = key;
                Definition = definition;
                Dish = dish;
                ReservedId = reservedId;
                SynthKey = synthKey;
            }

            internal string Key { get; }

            internal ItemDefinition Definition { get; }

            internal RCP.RecipeDish Dish { get; }

            internal uint ReservedId { get; }

            internal string SynthKey { get; }
        }

        private sealed class FoodEaten : IFoodEaten
        {
            internal FoodEaten(string itemId, float amount, bool drink)
            {
                ItemId = itemId;
                Amount = amount;
                Drink = drink;
            }

            public string ItemId { get; }

            public float Amount { get; }

            public bool Drink { get; }
        }

        [HarmonyPatch(typeof(RCP.RecipeDish), nameof(RCP.RecipeDish.recipe_id), MethodType.Getter)]
        private static class Patch_RecipeDish_RecipeId_Addons
        {
            // 原版从物品 key 的 __dish_ 后缀取编号，扩展食物取不到有效编号，存档会写错。这里改成保留 id。
            [HarmonyPostfix]
            private static void Postfix(RCP.RecipeDish __instance, ref uint __result)
            {
                if (TryGetOwner(__instance, out Entry entry))
                {
                    __result = entry.ReservedId;
                }
            }
        }

        [HarmonyPatch(typeof(Stomach.DishInStomach), MethodType.Constructor, new[] { typeof(ByteReader) })]
        private static class Patch_DishInStomach_Ctor_Addons
        {
            // Dh 是 readonly 字段，C# 不许在构造以外赋值，只能用反射写（读取仍然直接用 __instance.Dh）。
            private static readonly FieldInfo DhField = AccessTools.Field(typeof(Stomach.DishInStomach), nameof(Stomach.DishInStomach.Dh));

            // 原版读档时按 recipe_id 查 ODish。扩展食物不在 ODish 里，Dh 会是 null，readBinaryFrom 会丢掉这一条。
            // 回到 id 的位置读一次，按保留 id 补上 Dh，然后恢复读取位置。
            [HarmonyPrefix]
            private static void Prefix(ByteReader Ba, out ulong __state) => __state = Ba.position;

            [HarmonyPostfix]
            private static void Postfix(Stomach.DishInStomach __instance, ByteReader Ba, ulong __state)
            {
                if (__instance.Dh != null)
                {
                    return;
                }

                ulong end = Ba.position;
                Ba.position = __state;
                uint id = Ba.readUInt();
                Ba.position = end;
                if (TryGetById(id, out Entry entry))
                {
                    DhField.SetValue(__instance, entry.Dish);
                    entry.Dish.referred++;
                }
            }
        }

        [HarmonyPatch(typeof(Stomach), nameof(Stomach.addEffect), new[] { typeof(RCP.RecipeDish), typeof(bool), typeof(bool), typeof(bool) })]
        private static class Patch_Stomach_AddEffect_Addons
        {
            // 只统计玩家在自己的胃里吃（fine_pr_state 为真）的扩展食物。
            // addEffect 内部会改变 cost，所以在前缀里先算这次吃进去的比例。
            [HarmonyPrefix]
            private static void Prefix(Stomach __instance, RCP.RecipeDish Dh, bool fine_pr_state, out float __state)
            {
                __state = -1f;
                if (fine_pr_state && IsPlayerStomach(__instance) && TryGetOwner(Dh, out _))
                {
                    __state = __instance.getEatableLevel(Dh.cost);
                }
            }

            [HarmonyPostfix]
            private static void Postfix(RCP.RecipeDish Dh, float __state)
            {
                if (__state < 0f || !TryGetOwner(Dh, out Entry entry))
                {
                    return;
                }
                NotifyEaten(entry, Mathf.Clamp01(__state));
            }
        }
    }
}
