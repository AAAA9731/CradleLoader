using System;
using CradleLoader.API;
using XX;

namespace CradleLoader.Events
{
    /// <summary>
    /// 内置命令 <c>CL_RECIPE_UNLOCK &lt;配方 key&gt;</c>：让玩家学会一条配方（放一本配方书进贵重品栏，不弹获得提示）。
    /// key 是 <see cref="CraftingAPI.KeyOf"/> 的结果，或原版配方的 key。配方不存在、世界没开始时报警告。
    /// </summary>
    internal static class RecipeUnlockCommand
    {
        /// <summary>消费一行 CL_RECIPE_UNLOCK。</summary>
        internal static void Handle(StringHolder r)
        {
            try
            {
                Run(r);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "CL_RECIPE_UNLOCK");
            }
        }

        static void Run(StringHolder r)
        {
            string key = r._1;
            if (string.IsNullOrEmpty(key))
            {
                EventLog.Warn("CL_RECIPE_UNLOCK needs: CL_RECIPE_UNLOCK <recipe key>");
                return;
            }

            if (!CLAPI.Crafting.IsInstalled(key))
            {
                EventLog.Warn("CL_RECIPE_UNLOCK: no installed recipe with key '" + key + "'. A mod's recipe key is ModId_with_underscores__RecipeId.");
                return;
            }

            if (!CLAPI.Crafting.Unlock(key) && !CLAPI.Crafting.IsUnlocked(key))
            {
                // 已经学会的不算错；学不上（世界没开始等）才警告。
                EventLog.Warn("CL_RECIPE_UNLOCK: could not give the recipe book for '" + key + "' (no world is running?).");
            }
        }
    }
}
