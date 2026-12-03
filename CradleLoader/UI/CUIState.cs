namespace CradleLoader.UI
{
    /// <summary><see cref="CUIRuntime"/> 的生命周期状态。</summary>
    public enum CUIState
    {
        /// <summary>还没构建：没有 GameObject 和 UiBoxDesignerFamily。</summary>
        Unbuilt,

        /// <summary>已构建，正在显示。</summary>
        Shown,

        /// <summary>已构建，隐藏中。</summary>
        Hidden,

        /// <summary>已销毁，不能再用。</summary>
        Destroyed
    }
}
