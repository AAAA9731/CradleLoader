using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CradleLoader.API;
using CradleLoader.Crafting.Authoring;
using HarmonyLib;
using nel;

namespace CradleLoader.Crafting
{
    /// <summary>
    /// 配方的查询和学会。原版的"学会"就是贵重品栏里有这条配方的配方书，这里照做，不另存一份学会状态，
    /// 存档、读档、丢书都由原版的贵重品栏处理。
    /// </summary>
    internal static class CraftingStore
    {
        static readonly FieldInfo RecipeTableField = AccessTools.Field(typeof(RCP), "ARp");

        /// <summary>按 key 查原版配方表（原版配方和已装的模组配方都在里面）；表还没建好或查不到返回 null。</summary>
        internal static RCP.Recipe FindRecipe(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return null;
            }

            // 不用 RCP.Get：表没建好时它会空引用，这里要能安静地答"没有"。
            var table = RecipeTableField.GetValue(null) as List<RCP.Recipe>;
            return table?.FirstOrDefault(r => r.key == key);
        }

        /// <summary>贵重品栏；世界没开始时为 null。</summary>
        static ItemStorage Precious => GameSessionRuntime.IsWorldActive ? GameBinding.PreciousStorage : null;

        static NelItem BookOf(string key) => NelItem.GetById("Recipe_" + key, no_error: true);

        internal static bool IsUnlocked(string key)
        {
            ItemStorage precious = Precious;
            NelItem book = string.IsNullOrEmpty(key) ? null : BookOf(key);
            return precious != null && book != null && precious.getCount(book) > 0;
        }

        /// <summary>放一本配方书进贵重品栏。与原版 <c>NEL.cs</c> 开局放配方书的写法相同（<c>Add(item, 1, 0)</c>），不弹获得提示。</summary>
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

        /// <summary>进世界（新游戏或读档）时，把 <c>Unlock = Start</c> 的配方书补进贵重品栏，已有的不重复放。</summary>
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
