namespace CradleLoader.UI
{
    /// <summary>CUI 模块的入口。</summary>
    public static class UIAPI
    {
        /// <summary>按名字共享的 CUI：注册、查询、显示控制。</summary>
        public static CuiRegistry Cui { get; } = new();

        /// <summary>把 CUI 接到标题画面的按钮上：点击打开，取消键关闭，底部按钮条联动。</summary>
        public static MainMenuCuiFacade MainMenu { get; } = new();

        /// <summary>把 CUI 的内容接到游戏内 ESC 菜单的分类内容区上。</summary>
        public static GameMenuCuiFacade GameMenu { get; } = new();
    }
}
