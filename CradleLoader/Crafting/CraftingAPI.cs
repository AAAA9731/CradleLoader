using CradleLoader.Crafting.Authoring;

namespace CradleLoader.Crafting
{
    /// <summary>
    /// 自定义合成配方的代码入口，从 <see cref="CLAPI.Crafting"/> 取。配方本身由 .cct 定义（格式见 <see cref="CctDocument"/>），
    /// 这里只管查询和学会。学会就是贵重品栏里有这条配方的配方书，和原版一样。
    /// 配方 key 用 <see cref="KeyOf"/> 算，原版配方直接用原版 key。
    /// </summary>
    public sealed class CraftingAPI
    {
        internal CraftingAPI() { }

        /// <summary>模组的配方 Id 对应的游戏内 key，规则见 <see cref="CctDocument.RuntimeKey"/>。</summary>
        public string KeyOf(string modId, string recipeId) => CctDocument.RuntimeKey(modId, recipeId);

        /// <summary>这个 key 的配方是否已装进配方表。原版配方也算；游戏还没初始化配方表时为 false。</summary>
        public bool IsInstalled(string recipeKey) => CraftingStore.FindRecipe(recipeKey) != null;

        /// <summary>
        /// 玩家是否已经学会这条配方，即贵重品栏里有它的配方书。世界没开始时为 false，此时不能判断。
        /// </summary>
        public bool IsUnlocked(string recipeKey) => CraftingStore.IsUnlocked(recipeKey);

        /// <summary>
        /// 放一本配方书进贵重品栏，玩家即学会。配方不存在、已经学会或世界没开始时返回 false。
        /// 不弹获得提示。
        /// </summary>
        public bool Unlock(string recipeKey) => CraftingStore.Unlock(recipeKey);
    }
}
