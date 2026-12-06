// 被 .work/harness/loaderharness 链接编译：只能用基础库（BCL），不能引用游戏和 Unity。
using System;
using System.Collections.Generic;
using CradleLoader.Crafting.Authoring;

namespace CradleLoader.Crafting
{
    /// <summary>
    /// 游戏里查名字的接口。物品、配方、两种类别都用泛型，游戏里填 <c>NelItem</c>、<c>RCP.Recipe</c> 等，离线测试里填字符串，
    /// 这样 <see cref="RecipeIngredientBuilder"/> 本身不碰游戏类型。
    /// </summary>
    internal interface ICraftIngredientResolver<TItem, TRecipe, TCategory, TItemCategory>
    {
        /// <summary>物品 key 对应的物品；查不到返回 default。</summary>
        TItem FindItem(string key);

        /// <summary>配方 key（运行时 key 或原版 key）对应的已装配方；查不到返回 default。</summary>
        TRecipe FindRecipe(string key);

        /// <summary>食材类别名（原版 <c>RPI_CATEG</c>）是否认得。</summary>
        bool IsRecipeCategory(string name);

        /// <summary>物品分类名（原版 <c>NelItem.CATEG</c>）是否认得。</summary>
        bool IsItemCategory(string name);

        /// <summary>把若干食材类别名合成一个类别值；调用前所有名字都已通过 <see cref="IsRecipeCategory"/>。</summary>
        TCategory MakeCategory(IReadOnlyList<string> names);

        /// <summary>把若干物品分类名合成一个分类值；调用前所有名字都已通过 <see cref="IsItemCategory"/>。</summary>
        TItemCategory MakeItemCategory(IReadOnlyList<string> names);
    }

    /// <summary>一样材料翻译后的结果，字段名对应原版 <c>RecipeIngredient</c> 的构造参数。</summary>
    internal sealed class CraftIngredient<TItem, TRecipe, TCategory, TItemCategory>
    {
        public TItem Item;
        public TRecipe Recipe;
        public TCategory Category;
        public TItemCategory ItemCategory;
        public float Power;
        public int Need;
        public int Max;
        public int Grade;
        public int Index;
        public int NameId;
        public bool AllocOverQuantity;
    }

    /// <summary>一条配方的全部材料，顺序就是原版 <c>AIng</c> 的顺序：普通材料在前，每个"任选一组"依次跟在后面。</summary>
    internal sealed class CraftIngredients<TItem, TRecipe, TCategory, TItemCategory>
    {
        public readonly List<CraftIngredient<TItem, TRecipe, TCategory, TItemCategory>> Ingredients = new();

        /// <summary>原版 <c>Aor_splitter</c>：每个任选组第一样材料的下标。</summary>
        public readonly List<int> OrSplitters = new();

        /// <summary>出错的材料，每条一句英文，给日志和错误页用。非空时整条配方不能装。</summary>
        public readonly List<string> Errors = new();

        public bool Ok => Errors.Count == 0;
    }

    /// <summary>
    /// 把 <see cref="CctRecipe"/> 的材料翻译成原版 <c>RCP.RecipeIngredient</c> 的参数。错误不中途停，全部收进 <see cref="CraftIngredients{TItem,TRecipe,TCategory,TItemCategory}.Errors"/>，
    /// 方便一次看出全部问题。
    /// </summary>
    internal static class RecipeIngredientBuilder
    {
        /// <summary>原版 <c>RecipeIngredient</c> 的 <c>name_id</c> 默认值，-2 表示自动编号。</summary>
        public const int DefaultNameRule = -2;

        public static CraftIngredients<TItem, TRecipe, TCategory, TItemCategory> Build<TItem, TRecipe, TCategory, TItemCategory>(
            CctRecipe recipe,
            string modId,
            ICraftIngredientResolver<TItem, TRecipe, TCategory, TItemCategory> resolver)
        {
            var result = new CraftIngredients<TItem, TRecipe, TCategory, TItemCategory>();
            foreach (CctIngredient ingredient in recipe.Ingredients)
            {
                Add(result, ingredient, modId, resolver);
            }

            foreach (CctChoice choice in recipe.Choices)
            {
                // 原版读法：%RECIPE_OR 之后的每样材料归入新一组，组的起点记在 Aor_splitter 里。
                result.OrSplitters.Add(result.Ingredients.Count);
                foreach (CctIngredient option in choice.Options)
                {
                    Add(result, option, modId, resolver);
                }
            }
            return result;
        }

        static void Add<TItem, TRecipe, TCategory, TItemCategory>(
            CraftIngredients<TItem, TRecipe, TCategory, TItemCategory> result,
            CctIngredient ingredient,
            string modId,
            ICraftIngredientResolver<TItem, TRecipe, TCategory, TItemCategory> resolver)
        {
            string target = ingredient.Target ?? "";
            var item = new CraftIngredient<TItem, TRecipe, TCategory, TItemCategory>
            {
                Need = ingredient.Need,
                Max = ingredient.Need + ingredient.Extra,
                Grade = ingredient.Grade,
                Index = result.Ingredients.Count,
                Power = ingredient.Influence ?? 1f,
                NameId = ingredient.NameRule ?? DefaultNameRule,
                AllocOverQuantity = ingredient.NoOverfillPenalty,
            };

            bool ok = true;
            switch (ingredient.TargetKind)
            {
                case CctTargetKind.Item:
                    item.Item = resolver.FindItem(target);
                    if (EqualityComparer<TItem>.Default.Equals(item.Item, default))
                    {
                        result.Errors.Add($"item '{target}' does not exist");
                        ok = false;
                    }
                    break;

                case CctTargetKind.Category:
                    ok = TryCategoryNames(target, resolver.IsRecipeCategory, "food category", result.Errors, out string[] recipeNames);
                    if (ok) item.Category = resolver.MakeCategory(recipeNames);
                    break;

                case CctTargetKind.ItemCategory:
                    ok = TryCategoryNames(target, resolver.IsItemCategory, "item category", result.Errors, out string[] itemNames);
                    if (ok) item.ItemCategory = resolver.MakeItemCategory(itemNames);
                    break;

                case CctTargetKind.Recipe:
                    // 先找本模组的配方（运行时 key），找不到再按原文找原版或别的模组的配方。
                    item.Recipe = resolver.FindRecipe(CctDocument.RuntimeKey(modId, target));
                    if (EqualityComparer<TRecipe>.Default.Equals(item.Recipe, default))
                        item.Recipe = resolver.FindRecipe(target);
                    if (EqualityComparer<TRecipe>.Default.Equals(item.Recipe, default))
                    {
                        result.Errors.Add($"recipe '{target}' does not exist (looked for this mod's recipe first, then the game's and other mods' keys)");
                        ok = false;
                    }
                    break;

                default:
                    result.Errors.Add($"unknown target kind {ingredient.TargetKind}");
                    ok = false;
                    break;
            }

            if (ok)
            {
                result.Ingredients.Add(item);
            }
        }

        /// <summary>把 <c>A|B</c> 拆开逐个查名字；有查不到的全部记进 errors。</summary>
        static bool TryCategoryNames(string value, Func<string, bool> known, string what, List<string> errors, out string[] names)
        {
            names = CctCategories.Split(value);
            if (names.Length == 0)
            {
                errors.Add($"{what} is empty");
                return false;
            }

            bool ok = true;
            foreach (string name in names)
            {
                if (!known(name))
                {
                    // 原版的 calcCateg 对查不到的名字悄悄丢掉，这里要报出来。
                    errors.Add($"unknown {what} '{name}'");
                    ok = false;
                }
            }
            return ok;
        }
    }
}
