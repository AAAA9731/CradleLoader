using System.Collections.Generic;
using System.Linq;
using CradleLoader.API;
using CradleLoader.Crafting.Authoring;
using nel;

namespace CradleLoader.Crafting
{
    /// <summary>
    /// Recipe queries and learning. In the game "learned" means the recipe's recipe book is in the valuables inventory; this follows suit and keeps no separate learned state,
    /// so saving, loading and discarding books are all handled by the game's valuables inventory.
    /// </summary>
    internal static class CraftingStore
    {
        /// <summary>Looks up a key in the game's recipe table (holds both vanilla and installed mod recipes); null if the table is not built yet or the key is not found.</summary>
        internal static RCP.Recipe FindRecipe(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return null;
            }

            // Not RCP.Get: it throws a null reference before the table is built, and this must quietly answer "none".
            return RCP.ARp?.FirstOrDefault(r => r.key == key);
        }

        /// <summary>The valuables inventory; null before the world starts.</summary>
        static ItemStorage Precious => GameSessionRuntime.IsWorldActive ? GameBinding.PreciousStorage : null;

        static NelItem BookOf(string key) => NelItem.GetById("Recipe_" + key, no_error: true);

        internal static bool IsUnlocked(string key)
        {
            ItemStorage precious = Precious;
            NelItem book = string.IsNullOrEmpty(key) ? null : BookOf(key);
            return precious != null && book != null && precious.getCount(book) > 0;
        }

        /// <summary>Puts a recipe book into the valuables inventory. Same as how the game's <c>NEL.cs</c> adds starting recipe books (<c>Add(item, 1, 0)</c>); no pickup notice.</summary>
        internal static bool Unlock(string key)
        {
            ItemStorage precious = Precious;
            if (precious == null || FindRecipe(key) == null)
            {
                return false;
            }

            NelItem book = BookOf(key);
            if (book == null || precious.getCount(book) > 0)
            {
                return false;
            }

            precious.Add(book, 1, 0);
            return precious.getCount(book) > 0;
        }

        /// <summary>On entering the world (new game or load), adds the recipe books of <c>Unlock = Start</c> recipes to the valuables inventory, skipping those already there.</summary>
        internal static void GrantStartRecipes()
        {
            if (Precious == null)
            {
                return;
            }

            foreach (CraftEntry entry in CraftRegistry.Entries.Where(e => e.State == CraftState.Installed && e.Recipe.Unlock == CctUnlock.Start))
            {
                if (!IsUnlocked(entry.Key))
                {
                    Unlock(entry.Key);
                }
            }
        }
    }
}
