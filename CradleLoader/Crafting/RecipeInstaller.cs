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
    /// <summary>原版 <c>RCP.initScript</c> 读完 <c>Data/recipe</c> 之后，把模组的配方装进同一张表（<c>RCP.ARp</c>）。</summary>
    [HarmonyPatch(typeof(RCP), nameof(RCP.initScript))]
    internal static class Patch_RCP_initScript_Crafting
    {
        [HarmonyPostfix]
        static void Postfix() => CLAPI.Errors.Guard(RecipeInstaller.Install, "installing custom recipes");
    }

    /// <summary>
    /// 把扫描通过的配方装进原版配方表。分几遍做，顺序无关：
    /// 1. 检查 key 和物品 key 是否空闲，建 <c>RCP.Recipe</c> 并加进表（这样本模组配方之间能互相引用）；
    /// 2. 填材料。任何材料查不到就撤掉这条；被撤掉的配方又被别人引用的，那条也查不到，循环到不再有撤销；
    /// 3. 只给装成功的配方建配方书物品、登记文案。
    /// 第 3 遍才建物品，所以撤销时不用回收物品表里的条目。
    /// </summary>
    internal static class RecipeInstaller
    {
        const string Tag = "[CradleLoader.Crafting]";

        // 配方书的分类、颜色、图标照原版 RCP.initScript；饮品（IsWater）的两种颜色也照原版。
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

            // 合成走原版的 calcCateg，和原版读数据时用的是同一条路。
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

            // 第 1 遍：建 Recipe 对象并加进表。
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

            // 第 2 遍：填材料。撤销会让别人的引用失效，所以循环到一轮里没有撤销为止。每一轮都整条重建，免得留下上一轮的半成品。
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

            // 第 3 遍：配方书物品和文案，只给装成功的。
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

        /// <summary>先按原版物品 key 查；查不到再当作 Addons 物品 id（如 <c>mymod.berry</c>）换算成原版 key 查。合成表里模组物品写的是 Addons id。</summary>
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

        /// <summary>key 被占用时返回原因，空闲返回 null。</summary>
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
        /// 原版 <c>%</c> 属性的效果。没写的保留 <c>RCP.Recipe</c> 的默认值；饮品照原版，在 CostReduceRatio 之后再乘 1.35。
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

        /// <summary>按原版 <c>RCP.initScript</c> 的写法建配方书，编号用扩展物品的 <c>ushort.MaxValue</c>。</summary>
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
        /// 配方名和说明写进 CradleLoader 的文案表，原版 <c>Recipe.title</c> 查的 <c>Recipe_title_</c> 和 <c>Recipe_desc_</c> key 就能查到。
        /// 文案本身可以是 <c>&amp;&amp;key</c>，由文案表求值。炼金类的名字是产出物品的，不登记 title。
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
            // 重新安装（原版重跑 initScript）时文案已经在，不再登记，免得每次都报重复。
            if (!CLAPI.Localization.Contains(key))
            {
                CLAPI.Localization.Register(key, new LocalizedText(text), Tag);
            }
        }
    }
}
