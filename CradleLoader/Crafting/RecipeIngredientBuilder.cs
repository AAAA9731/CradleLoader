// Linked into .work/harness/loaderharness: may use only the base class library (BCL), no references to the game or Unity.
using System;
using System.Collections.Generic;
using CradleLoader.Crafting.Authoring;

namespace CradleLoader.Crafting
{
    /// <summary>
    /// Name lookup into the game. Items, recipes and both category kinds are generic: the game fills in <c>NelItem</c>, <c>RCP.Recipe</c> etc., offline tests fill in strings,
    /// so <see cref="RecipeIngredientBuilder"/> itself never touches game types.
    /// </summary>
    internal interface ICraftIngredientResolver<TItem, TRecipe, TCategory, TItemCategory>
    {
        /// <summary>The item for an item key; default if not found.</summary>
        TItem FindItem(string key);

        /// <summary>The installed recipe for a recipe key (runtime key or vanilla key); default if not found.</summary>
        TRecipe FindRecipe(string key);

        /// <summary>Whether an ingredient category name (the game's <c>RPI_CATEG</c>) is recognized.</summary>
        bool IsRecipeCategory(string name);

        /// <summary>Whether an item category name (the game's <c>NelItem.CATEG</c>) is recognized.</summary>
        bool IsItemCategory(string name);

        /// <summary>Combines several ingredient category names into one category value; all names have already passed <see cref="IsRecipeCategory"/>.</summary>
        TCategory MakeCategory(IReadOnlyList<string> names);

        /// <summary>Combines several item category names into one category value; all names have already passed <see cref="IsItemCategory"/>.</summary>
        TItemCategory MakeItemCategory(IReadOnlyList<string> names);
    }

    /// <summary>One translated ingredient; field names match the constructor parameters of the game's <c>RecipeIngredient</c>.</summary>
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

    /// <summary>All ingredients of a recipe in the game's <c>AIng</c> order: regular ingredients first, then each "pick one" group in turn.</summary>
    internal sealed class CraftIngredients<TItem, TRecipe, TCategory, TItemCategory>
    {
        public readonly List<CraftIngredient<TItem, TRecipe, TCategory, TItemCategory>> Ingredients = new();

        /// <summary>The game's <c>Aor_splitter</c>: index of the first ingredient of each pick-one group.</summary>
        public readonly List<int> OrSplitters = new();

        /// <summary>Ingredient errors, one English sentence each, for the log and the error page. When non-empty the whole recipe cannot be installed.</summary>
        public readonly List<string> Errors = new();

        public bool Ok => Errors.Count == 0;
    }

    /// <summary>
    /// Translates <see cref="CctRecipe"/> ingredients into parameters of the game's <c>RCP.RecipeIngredient</c>. Errors do not stop it midway; all are collected in <see cref="CraftIngredients{TItem,TRecipe,TCategory,TItemCategory}.Errors"/>
    /// so every problem shows up at once.
    /// </summary>
    internal static class RecipeIngredientBuilder
    {
        /// <summary>Default <c>name_id</c> of the game's <c>RecipeIngredient</c>; -2 means automatic numbering.</summary>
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
                // As the game reads it: each ingredient after %RECIPE_OR starts a new group, whose start is recorded in Aor_splitter.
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
                    // Look up this mod's recipe (runtime key) first, then vanilla or another mod's recipe by the text as written.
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

        /// <summary>Splits <c>A|B</c> and looks up each name; every name not found goes into errors.</summary>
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
                    // The game's calcCateg silently drops unknown names; they must be reported here.
                    errors.Add($"unknown {what} '{name}'");
                    ok = false;
                }
            }
            return ok;
        }
    }
}
