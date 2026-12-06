using CradleLoader.API;

namespace CradleLoader.Crafting
{
    /// <summary>自定义合成配方的启动入口：扫描配方表，并在每次进世界时补上"开局就会"的配方书。</summary>
    internal static class CraftingModule
    {
        internal static void Initialize()
        {
            // 装配方的补丁可能比启动扫描先跑（它会自己扫一次），这里不能再扫，否则安装状态会丢。
            CraftRegistry.EnsureScanned();
            CLAPI.Game.Callbacks.WorldStarted += OnWorldStarted;
        }

        // 游戏回调在原版调用栈里同步发，放书要改贵重品栏，排到 CradleLoader 的下一次每帧派发再做（同 Addons）。
        static void OnWorldStarted(object sender, WorldStartedEventArgs data)
            => Infra.CallbackRuntime.Enqueue(CraftingStore.GrantStartRecipes);
    }
}
