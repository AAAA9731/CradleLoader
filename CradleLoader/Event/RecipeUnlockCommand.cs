using System;
using CradleLoader.API;
using XX;

namespace CradleLoader.Events
{
    /// <summary>
    /// Built-in command <c>CL_RECIPE_UNLOCK &lt;recipe key&gt;</c>: teaches the player a recipe (puts a recipe book into the valuables inventory without a pickup notice).
    /// key is the result of <see cref="CradleLoader.Crafting.CraftingAPI.KeyOf"/>, or a vanilla recipe key. Warns if the recipe does not exist or the world has not started.
    /// </summary>
    internal static class RecipeUnlockCommand
    {
        /// <summary>Consumes one CL_RECIPE_UNLOCK line.</summary>
        internal static void Handle(StringHolder r)
        {
            string at = EventLine.At(EventLine.Where(r));
            try
            {
                Run(r, at);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "CL_RECIPE_UNLOCK" + at);
            }
        }

        // at is the location appended to error messages (EventLine.At), computed by Handle.
        static void Run(StringHolder r, string at)
        {
            string key = r._1;
            if (string.IsNullOrEmpty(key))
            {
                EventLog.Warn("CL_RECIPE_UNLOCK needs: CL_RECIPE_UNLOCK <recipe key>" + at);
                return;
            }

            if (!CLAPI.Crafting.IsInstalled(key))
            {
                EventLog.Warn("CL_RECIPE_UNLOCK: no installed recipe with key '" + key + "'. A mod's recipe key is ModId_with_underscores__RecipeId" + at + ".");
                return;
            }

            if (!CLAPI.Crafting.Unlock(key) && !CLAPI.Crafting.IsUnlocked(key))
            {
                // Already learned is not an error; warn only when it cannot be learned (world not started, etc.).
                EventLog.Warn("CL_RECIPE_UNLOCK: could not give the recipe book for '" + key + "' (no world is running?)" + at + ".");
            }
        }
    }
}
