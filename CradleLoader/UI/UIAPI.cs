namespace CradleLoader.UI
{
    /// <summary>CradleLoader.UI 对外的唯一入口，只做转发与创建，不含业务逻辑。</summary>
    public static class UIAPI
    {
        /// <summary>CUI 实例与 .cuisln 图的注册、查询与显示控制。</summary>
        public static CuiRegistry Cui { get; } = new();

        /// <summary>把 CUI / CUI 状态机接到主菜单按钮上（点击打开、取消键关闭、底部按钮条联动）。</summary>
        public static MainMenuCuiFacade MainMenu { get; } = new();

        /// <summary>把 CUI 的内容接到游戏内 ESC 菜单的分类内容区上。</summary>
        public static GameMenuCuiFacade GameMenu { get; } = new();
    }
}
