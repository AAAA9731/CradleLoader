using System;
using System.Collections.Generic;
using System.Linq;
using CradleLoader.Crafting.Authoring;
using CradleLoader.Localization;
using HarmonyLib;
using nel;
using XX;

namespace CradleLoader.Crafting
{
    /// <summary>After the game's <c>RCP.initScript</c> reads <c>Data/recipe</c>, installs mod recipes into the same table (<c>RCP.ARp</c>).</summary>
    [HarmonyPatch(typeof(RCP), nameof(RCP.initScript))]
    internal static class Patch_RCP_initScript_Crafting
    {
        [HarmonyPostfix]
        static void Postfix() => CLAPI.Errors.Guard(RecipeInstaller.Install, "installing custom recipes");
    }

    /// <summary>
    /// Installs scanned recipes into the game's recipe table. Done in several passes, so order does not matter:
    /// 1. Check that the key and item key are free, create <c>RCP.Recipe</c> and add it to the table (so this mod's recipes can reference each other);
    /// 2. Fill in ingredients. If any ingredient is not found the recipe is removed; a recipe referencing a removed one then fails too, so this loops until nothing more is removed;
    /// 3. Create recipe book items and register strings only for recipes installed successfully.
    /// Items are created only in pass 3, so removal never needs to reclaim item table entries.
    /// </summary>
    internal static class RecipeInstaller
    {
        const string Tag = "[CradleLoader.Crafting]";

        // Recipe book category, colors and icon follow the game's RCP.initScript; the two drink (IsWater) colors also follow the game.
        const uint BookCategory = 2097153u;
        const uint BookColor = 4294942310u;
        const uint ActiholWaterColor = 4281388200u;
        const uint WaterColor = 4293998648u;
        const int WaterIcon = 54;
        const int BookDefaultPrice = 140;

        sealed class Live
        {
            internal CraftEntry Entry;
            internal RCP.Recipe Recipe;
        }

        sealed class GameResolver : ICraftIngredientResolver<NelItem, RCP.Recipe, RCP.RPI_CATEG, NelItem.CATEG>
        {
            public NelItem FindItem(string key) => FindItemByKeyOrAddonId(key);

            public RCP.Recipe FindRecipe(string key) => RCP.Get(key);

            public bool IsRecipeCategory(string name) => FEnum<RCP.RPI_CATEG>.TryParse(name, out _);

            public bool IsItemCategory(string name) => FEnum<NelItem.CATEG>.TryParse(name, out _);

            // Combining goes through the game's calcCateg, the same path the game uses when reading data.
            public RCP.RPI_CATEG MakeCategory(IReadOnlyList<string> names) => RCP.calcCateg(string.Join("|", names), out _);

            public NelItem.CATEG MakeItemCategory(IReadOnlyList<string> names) => NelItem.calcCateg(string.Join("|", names));
        }

        internal static void Install()
        {
            CraftRegistry.EnsureScanned();
            List<RCP.Recipe> table = RCP.ARp;
            if (table == null)
            {
                Plugin.Logger.LogError($"{Tag} The game's recipe table is not ready; no custom recipes were installed.");
                return;
            }

            foreach (CraftEntry entry in CraftRegistry.Entries)
            {
                if (entry.Rejected)
                {
                    continue;
                }

                entry.State = CraftState.Pending;
                entry.Reason = null;
            }

            // Pass 1: create Recipe objects and add them to the table.
            var live = new List<Live>();
            foreach (CraftEntry entry in CraftRegistry.Entries.Where(e => !e.Rejected))
            {
                string taken = KeyTaken(entry, table);
                if (taken != null)
                {
                    Fail(entry, taken, table, null);
                    continue;
                }

                var recipe = new RCP.Recipe(entry.Key, CategOf(entry.Recipe.Kind));
                ApplyProperties(recipe, entry.Recipe);

                if (entry.Recipe.Kind == CctRecipeKind.Alchemy)
                {
                    NelItem result = FindItemByKeyOrAddonId(entry.Recipe.ResultItem);
                    if (result == null)
                    {
                        Fail(entry, $"the result item '{entry.Recipe.ResultItem}' does not exist", table, null);
                        continue;
                    }
                    recipe.Completion = result;
                }

                table.Add(recipe);
                live.Add(new Live { Entry = entry, Recipe = recipe });
            }

            // Pass 2: fill in ingredients. Removals invalidate others' references, so loop until a round has no removal. Each round rebuilds the whole recipe so no half-built state from the previous round is left.
            var resolver = new GameResolver();
            bool changed;
            do
            {
                changed = false;
                for (int i = live.Count - 1; i >= 0; i--)
                {
                    Live item = live[i];
                    var built = RecipeIngredientBuilder.Build<NelItem, RCP.Recipe, RCP.RPI_CATEG, NelItem.CATEG>(item.Entry.Recipe, item.Entry.ModId, resolver);
                    if (!built.Ok)
                    {
                        Fail(item.Entry, string.Join("; ", built.Errors), table, item.Recipe);
                        live.RemoveAt(i);
                        changed = true;
                        continue;
                    }

                    item.Recipe.AIng = new List<RCP.RecipeIngredient>();
                    foreach (CraftIngredient<NelItem, RCP.Recipe, RCP.RPI_CATEG, NelItem.CATEG> p in built.Ingredients)
                    {
                        item.Recipe.AIng.Add(new RCP.RecipeIngredient(p.Item, p.Recipe, p.Category, p.ItemCategory, p.Power, p.Need, p.Max, p.Grade, p.Index, p.NameId, p.AllocOverQuantity));
                    }
                    item.Recipe.Aor_splitter = built.OrSplitters.ToArray();
                }
            }
            while (changed);

            // Pass 3: recipe book items and strings, only for recipes installed successfully.
            foreach (Live item in live)
            {
                NelItem book = CreateBook(item.Entry);
                if (book == null)
                {
                    Fail(item.Entry, "the game rejected the recipe book item 'Recipe_" + item.Entry.Key + "'", table, item.Recipe);
                    continue;
                }

                RegisterTexts(item.Entry);
                item.Entry.State = CraftState.Installed;
            }

            int installed = CraftRegistry.Entries.Count(e => e.State == CraftState.Installed);
            Plugin.Logger.LogInfo($"{Tag} Installed {installed} custom recipe(s) into the game's recipe table.");
        }

        /// <summary>Looks up a vanilla item key first; if not found, treats it as an Addons item id (e.g. <c>mymod.berry</c>) and converts it to a vanilla key. Crafting tables refer to mod items by Addons id.</summary>
        static NelItem FindItemByKeyOrAddonId(string key)
        {
            NelItem item = NelItem.GetById(key, no_error: true);
            if (item != null)
            {
                return item;
            }

            string nativeKey = Addons.Adapters.AliceItemCatalogAdapter.NativeKeyOfAddonId(Addons.CLAddonsAPI.Catalog, key);
            return nativeKey == null ? null : NelItem.GetById(nativeKey, no_error: true);
        }

        /// <summary>Returns why the key is taken, or null if it is free.</summary>
        static string KeyTaken(CraftEntry entry, List<RCP.Recipe> table)
        {
            if (table.Any(r => r.key == entry.Key))
            {
                return $"the recipe key '{entry.Key}' is already used by the game or another mod";
            }

            if (NelItem.GetById("Recipe_" + entry.Key, no_error: true) != null)
            {
                return $"the item key 'Recipe_{entry.Key}' is already used by the game or another mod";
            }

            return null;
        }

        static void Fail(CraftEntry entry, string reason, List<RCP.Recipe> table, RCP.Recipe recipe)
        {
            if (recipe != null)
            {
                table.Remove(recipe);
            }

            entry.State = CraftState.Failed;
            entry.Reason = reason;
            string label = $"custom recipe '{entry.RecipeId}' of {entry.TableName} (mod '{entry.ModId}')";
            CLAPI.Errors.Report(new InvalidOperationException(reason), "installing " + label);
        }

        static RCP.RP_CATEG CategOf(CctRecipeKind kind)
        {
            switch (kind)
            {
                case CctRecipeKind.Cook: return RCP.RP_CATEG.COOK;
                case CctRecipeKind.Alchemy: return RCP.RP_CATEG.ALCHEMY;
                case CctRecipeKind.Aroma: return RCP.RP_CATEG.ALOMA;
                case CctRecipeKind.Actihol: return RCP.RP_CATEG.ACTIHOL;
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "unknown recipe kind");
            }
        }

        /// <summary>
        /// Effects of the game's <c>%</c> properties. Unset ones keep <c>RCP.Recipe</c> defaults; drinks follow the game, multiplying by a further 1.35 after CostReduceRatio.
        /// </summary>
        static void ApplyProperties(RCP.Recipe recipe, CctRecipe cct)
        {
            if (cct.CostReduceRatio.HasValue) recipe.cost_reduce_ratio = cct.CostReduceRatio.Value;
            if (cct.Cost.HasValue) recipe.cost = cct.Cost.Value;
            if (cct.AfterPrice.HasValue) recipe.after_price = cct.AfterPrice.Value;
            if (cct.Stockable.HasValue) recipe.stockable = cct.Stockable.Value;
            recipe.do_not_rotting = cct.DoNotRot;
            recipe.edible_in_battle = cct.EdibleInBattle;
            if (cct.IsWater)
            {
                recipe.is_water = true;
                recipe.cost_reduce_ratio *= 1.35f;
                recipe.edible_in_battle = true;
            }
            recipe.create_count = cct.ResultCount;
        }

        /// <summary>Creates a recipe book the way the game's <c>RCP.initScript</c> does, numbered with extended items' <c>ushort.MaxValue</c>.</summary>
        static NelItem CreateBook(CraftEntry entry)
        {
            CctRecipe cct = entry.Recipe;
            RCP.RP_CATEG categ = CategOf(cct.Kind);
            var book = new NelItem("Recipe_" + entry.Key, 0, BookDefaultPrice, 1)
            {
                category = (NelItem.CATEG)BookCategory,
                FnGetName = NelItem.fnGetNameRecipe,
                FnGetDesc = NelItem.fnGetDescRecipe,
                FnGetDetail = NelItem.fnGetDetailRecipe,
                specific_icon_id = RCP.ctg2iconId(categ),
                SpecificColor = C32.d2c(BookColor),
            };
            if (cct.BookPrice.HasValue) book.price = cct.BookPrice.Value;
            if (cct.IsWater)
            {
                book.specific_icon_id = WaterIcon;
                book.SpecificColor = C32.d2c(categ == RCP.RP_CATEG.ACTIHOL ? ActiholWaterColor : WaterColor);
            }
            return NelItem.CreateItemEntry("Recipe_" + entry.Key, book, ushort.MaxValue);
        }

        /// <summary>
        /// Writes the recipe name and description into CradleLoader's string table, so the <c>Recipe_title_</c> and <c>Recipe_desc_</c> keys the game's <c>Recipe.title</c> looks up resolve.
        /// The strings themselves can be <c>&amp;&amp;key</c>, resolved by the string table. Alchemy names come from the product item, so no title is registered.
        /// </summary>
        static void RegisterTexts(CraftEntry entry)
        {
            CctRecipe cct = entry.Recipe;
            if (cct.Kind != CctRecipeKind.Alchemy && !string.IsNullOrEmpty(cct.Title))
            {
                RegisterText("Recipe_title_" + entry.Key, cct.Title);
            }

            if (!string.IsNullOrEmpty(cct.Description))
            {
                RegisterText("Recipe_desc_" + entry.Key, cct.Description);
            }
        }

        static void RegisterText(string key, string text)
        {
            // On reinstall (the game reruns initScript) the strings already exist; skip registering so duplicates are not reported every time.
            if (!CLAPI.Localization.Contains(key))
            {
                CLAPI.Localization.Register(key, new LocalizedText(text), Tag);
            }
        }
    }
}
