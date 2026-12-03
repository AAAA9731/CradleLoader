namespace CradleLoader.UI
{
    /// <summary>CUI 实例与 .cuisln 图的注册/查询/显示控制；只做转发，实际逻辑在内部 <c>CUIManager</c>。</summary>
    public sealed class CuiRegistry
    {
        internal CuiRegistry() { }

        /// <summary>手动注册一个 CUI 实例为按名字的进程级共享实例。</summary>
        /// <exception cref="System.ArgumentException">同名 CUI 已注册</exception>
        public CUIRuntime Register(ICUI cui) => CUIManager.Register(cui);

        /// <summary>查询按名字共享注册的 CUI 运行时实例；未注册则抛出。</summary>
        /// <exception cref="System.ArgumentException">name 未注册</exception>
        public CUIRuntime Get(string name) => CUIManager.Get(name);

        /// <summary>查询按名字共享注册的 CUI 运行时实例；未注册返回 false。</summary>
        public bool TryGet(string name, out CUIRuntime runtime) => CUIManager.TryGet(name, out runtime);

        /// <summary>指定名称的 CUI 是否已按名字注册（自动注册或手动注册）。</summary>
        public bool IsRegistered(string name) => CUIManager.IsRegistered(name);

        /// <summary>查询一份已编译 .cuisln 图的不可变蓝图；未注册返回 false。</summary>
        public bool TryGetGraph(string graphName, out CUIGraphDefinition definition) =>
            CUIManager.TryGetGraph(graphName, out definition);

        /// <summary>初始化时为该图自动创建的默认共享 <see cref="CUISolution"/> 实例。</summary>
        /// <exception cref="System.ArgumentException">graphName 未注册</exception>
        public CUISolution GetDefaultSolution(string graphName) => CUIManager.GetDefaultSolution(graphName);

        /// <summary>显示指定按名字共享的 CUI；尚未构建会先构建（GetUIWindow + BuildUI）再激活。</summary>
        /// <exception cref="System.ArgumentException">name 未注册</exception>
        public void Show(string name) => CUIManager.ShowUI(name);

        /// <summary>隐藏指定按名字共享的 CUI（不销毁，可再次 <see cref="Show"/>）。</summary>
        /// <exception cref="System.ArgumentException">name 未注册</exception>
        public void Hide(string name) => CUIManager.HideUI(name);

        /// <summary>销毁指定按名字共享的 CUI 的运行时对象；销毁后不可再显示。</summary>
        /// <exception cref="System.ArgumentException">name 未注册</exception>
        public void Close(string name) => CUIManager.CloseUI(name);

        /// <summary>让指定按名字共享的 CUI 抢占引擎输入焦点。</summary>
        /// <exception cref="System.ArgumentException">name 未注册</exception>
        public void Focus(string name) => CUIManager.FocusUI(name);

        /// <summary>查询指定按名字共享的 CUI 当前所处的生命周期状态。</summary>
        /// <exception cref="System.ArgumentException">name 未注册</exception>
        public CUIState GetState(string name) => CUIManager.GetState(name);
    }
}
