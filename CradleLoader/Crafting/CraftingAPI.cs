using CradleLoader.Crafting.Authoring;

namespace CradleLoader.Crafting
{
    /// <summary>
    /// Code entry point for custom crafting recipes, from <see cref="CLAPI.Crafting"/>. Recipes themselves are defined in .cct (format: <see cref="CctDocument"/>);
    /// this only handles queries and learning. Learning means the recipe's recipe book is in the valuables inventory, as in the game.
    /// Recipe keys are computed with <see cref="KeyOf"/>; vanilla recipes use their vanilla key.
    /// </summary>
    public sealed class CraftingAPI
    {
        internal CraftingAPI() { }

        /// <summary>In-game key for a mod recipe Id; rules in <see cref="CctDocument.RuntimeKey"/>.</summary>
        public string KeyOf(string modId, string recipeId) => CctDocument.RuntimeKey(modId, recipeId);

        /// <summary>Whether the recipe with this key is installed in the recipe table. Vanilla recipes count; false before the game initializes the recipe table.</summary>
        public bool IsInstalled(string recipeKey) => CraftingStore.FindRecipe(recipeKey) != null;

        /// <summary>
        /// Whether the player has learned this recipe, i.e. its recipe book is in the valuables inventory. False before the world starts, when it cannot be determined.
        /// </summary>
        public bool IsUnlocked(string recipeKey) => CraftingStore.IsUnlocked(recipeKey);

        /// <summary>
        /// Puts a recipe book into the valuables inventory, so the player learns it. Returns false if the recipe does not exist, is already learned, or the world has not started.
        /// No pickup notice is shown.
        /// </summary>
        public bool Unlock(string recipeKey) => CraftingStore.Unlock(recipeKey);
    }
}
