namespace CradleLoader.UI
{
    /// <summary>按名字共享的 CUI：注册、查询、显示控制。从 <see cref="UIAPI.Cui"/> 取。</summary>
    public sealed class CuiRegistry
    {
        internal CuiRegistry() { }

        /// <summary>把一个 CUI 注册成按名字共享的实例；标了 <see cref="CUIAutoRegistrationAttribute"/> 的在启动时已自动注册。</summary>
        /// <exception cref="System.ArgumentException">同名 CUI 已注册。</exception>
        public CUIRuntime Register(ICUI cui) => CUIManager.Register(cui);

        /// <exception cref="System.ArgumentException"><paramref name="name"/> 没有注册。</exception>
        public CUIRuntime Get(string name) => CUIManager.Get(name);

        /// <summary>没有注册时返回 false。</summary>
        public bool TryGet(string name, out CUIRuntime runtime) => CUIManager.TryGet(name, out runtime);

        public bool IsRegistered(string name) => CUIManager.TryGet(name, out _);

        /// <summary>显示；还没构建时先构建（GetUIWindow + BuildUI）。</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> 没有注册。</exception>
        public void Show(string name) => CUIManager.Get(name).Show();

        /// <summary>隐藏，不销毁，可以再 <see cref="Show"/>。</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> 没有注册。</exception>
        public void Hide(string name) => CUIManager.Get(name).Hide();

        /// <summary>销毁，之后不能再显示。</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> 没有注册。</exception>
        public void Close(string name) => CUIManager.Get(name).Destroy();

        /// <summary>让这个 CUI 拿到原版的输入焦点。</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> 没有注册。</exception>
        public void Focus(string name) => CUIManager.Get(name).Focus();

        /// <exception cref="System.ArgumentException"><paramref name="name"/> 没有注册。</exception>
        public CUIState GetState(string name) => CUIManager.Get(name).State;
    }
}
