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
    /// Extended food: registration builds a stand-in recipe (<c>RCP.Recipe</c>) and a <c>RecipeDish</c> attached to the item's <c>RecipeInfo.DishInfo</c>, without adding them to the recipe table.
    /// Fullness and effects come from the definition; <c>IFoodBehavior.OnEat</c> is called after the player eats or drinks it.
    /// </summary>
    internal static class AliceFoodAdapter
    {
        private const string SynthPrefix = "cl_food_";

        // Reserved recipe_id of extended food: the top bit is 1 and the low 30 bits are the FNV-1a hash of the item key. Vanilla dish_ids count up from 0 and never reach this range.
        private const uint ReservedBase = 0x40000000u;

        private const uint Mask30 = 0x3FFFFFFFu;

        private static readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

        private static readonly Dictionary<uint, Entry> byId = new Dictionary<uint, Entry>();

        private static bool collisionReported;

        /// <summary>Number of times the player ate or drank extended food (whether or not the definition has a behavior).</summary>
        internal static int Eaten { get; private set; }

        /// <summary>Key of the hidden item built when registering food (<paramref name="itemKey"/> is the food's vanilla key).</summary>
        internal static string HiddenKeyOf(string itemKey) => "Recipe_" + SynthPrefix + itemKey;

        /// <summary>
        /// Registers extended food: builds the stand-in recipe and dish, sets them as the item's RecipeInfo, category FOOD (plus WATER for drinks).
        /// Registering the same key again replaces the old registration and keeps the recipe_id. The caller clears the Use values first.
        /// </summary>
        internal static void Register(NelItem item, ItemDefinition definition)
        {
            ItemFoodInfo food = definition.Food ?? throw new ArgumentException("Addons item " + definition.Id + " has no food info.", nameof(definition));
            string synthKey = SynthPrefix + item.key;
            uint reservedId = entries.TryGetValue(item.key, out Entry old) ? old.ReservedId : AllocateId(item.key);

            // The stand-in recipe is not added to RCP's recipe table, so it does not show in the recipe book. Completion points to the item itself, and the display name is the item name.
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

            // Effect levels -100 to 100 become OEffect x (-1 to 1) with y 1. finalizeDishEffect is not called; its signature differs between 0.29 and 0.30.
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

            // Store checkout (NelItemManager.confirmStoreCheckout) and the canteen store (UiLunchStore) call RCP.Recipe.RecipeItem.touchObtainCount(), which null-refs when the item does not exist.
            // So a hidden item is added here, category OTHER, is_recipe false.
            string hiddenKey = HiddenKeyOf(item.key);
            NelItem.CreateItemEntry(hiddenKey, new NelItem(hiddenKey, 0, 0, 1) { category = NelItem.CATEG.OTHER }, ushort.MaxValue, no_error: true);

            var entry = new Entry(item.key, definition, dh, reservedId, synthKey);
            entries[item.key] = entry;
            byId[reservedId] = entry;
        }

        /// <summary>Called when the item is not extended food; removes the registration.</summary>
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

        /// <summary>Gets the dish of extended food by the item's vanilla key.</summary>
        internal static bool TryGet(string key, out RCP.RecipeDish dish)
        {
            dish = null;
            if (key != null && entries.TryGetValue(key, out Entry entry))
            {
                dish = entry.Dish;
            }
            return dish != null;
        }

        /// <summary>True if the dish belongs to currently registered extended food; replaced old dishes do not count.</summary>
        private static bool TryGetOwner(RCP.RecipeDish dh, out Entry entry)
        {
            entry = null;
            return dh != null && dh.ItemData != null && entries.TryGetValue(dh.ItemData.key, out entry) && entry.Dish == dh;
        }

        private static bool TryGetById(uint id, out Entry entry) => byId.TryGetValue(id, out entry);

        /// <summary>The stomach is the player's (NelItemManager.StmNoel), not a temporary one.</summary>
        private static bool IsPlayerStomach(Stomach stomach) =>
            stomach != null && stomach == (M2DBase.Instance as NelM2DBase)?.IMNG?.StmNoel;

        /// <summary>
        /// Allocates a reserved id. On a hash collision with other extended food it moves to the next free slot; only the first collision is reported.
        /// Saves store the id; if two colliding foods swap registration order, their ids swap too.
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

        /// <summary>FNV-1a (32-bit), low 30 bits.</summary>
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

        /// <summary>Eating or drinking one serving of extended food: counts it and calls OnEat if the definition has a behavior. amount is the share eaten into the stomach (0 to 1).</summary>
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
            // The game takes the number from the __dish_ suffix of the item key; extended food has no valid number there and the save would be wrong. Uses the reserved id instead.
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
            // Dh is a readonly field and C# forbids assigning it outside the constructor, so it is written through reflection (reads still use __instance.Dh directly).
            private static readonly FieldInfo DhField = AccessTools.Field(typeof(Stomach.DishInStomach), nameof(Stomach.DishInStomach.Dh));

            // On load the game looks up ODish by recipe_id. Extended food is not in ODish, so Dh would be null and readBinaryFrom would drop the entry.
            // Go back to the id position and read it once, fill Dh from the reserved id, then restore the read position.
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
            // Only counts extended food the player eats in their own stomach (fine_pr_state true).
            // addEffect changes cost internally, so the share eaten this time is computed in the prefix first.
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
