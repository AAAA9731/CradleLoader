using System.Reflection;

namespace CradleLoader.UI
{
    /// <summary>
    /// 按名字共享的 CUI：注册、查询、显示控制。从 <see cref="UIAPI.Cui"/> 取。
    /// 名字是 <c>模组 Id/文件名</c>（见 <see cref="NameFor"/>），比如 <c>MyMod/Settings</c>。
    /// </summary>
    public sealed class CuiRegistry
    {
        internal CuiRegistry() { }

        /// <summary>
        /// 生成代码的 <see cref="ICUI.Name"/>：<c>模组 Id/文件名</c>，两个模组都有 Settings.cui 也不撞名。
        /// 模组 Id：模组包里的程序集用包的 Id，别的程序集用程序集名。
        /// </summary>
        public string NameFor(Assembly assembly, string fileName) => CUIManager.QualifiedName(assembly, fileName);

        /// <summary>把一个 CUI 注册成按名字共享的实例；标了 <see cref="CUIAutoRegistrationAttribute"/> 的已经自动注册（生成的类第一次按名字取时才创建）。</summary>
        /// <exception cref="System.ArgumentException">同名 CUI 已注册。</exception>
        public CUIRuntime Register(ICUI cui) => CUIManager.Register(cui);

        /// <summary>按名字取共享的运行时实例；自动注册了、还没创建的这时才创建（构造函数抛的异常照常抛出）。</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> 没有注册。</exception>
        public CUIRuntime Get(string name) => CUIManager.Get(name);

        /// <summary>同 <see cref="Get"/>，但没有注册时返回 false 而不抛异常。</summary>
        public bool TryGet(string name, out CUIRuntime runtime) => CUIManager.TryGet(name, out runtime);

        /// <summary>名字是否已注册（自动注册了、还没创建实例的也算）；只查不创建。</summary>
        public bool IsRegistered(string name) => CUIManager.IsRegistered(name);

        /// <summary>显示；还没构建时先构建（GetUIWindow + BuildUI）。</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> 没有注册。</exception>
        public void Show(string name) => CUIManager.Get(name).Show();

        /// <summary>隐藏，不销毁，可以再 <see cref="Show"/>。</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> 没有注册。</exception>
        public void Hide(string name) => CUIManager.Created(name)?.Hide();

        /// <summary>销毁并注销名字，之后可以用这个名字再注册。自动注册的还没创建时只注销名字。</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> 没有注册。</exception>
        public void Close(string name)
        {
            if (!CUIManager.ForgetPending(name))
            {
                CUIManager.Get(name).Destroy();
            }
        }

        /// <summary>让这个 CUI 拿到原版的输入焦点；没在显示时什么都不做。</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> 没有注册。</exception>
        public void Focus(string name) => CUIManager.Created(name)?.Focus();

        /// <summary>自动注册的还没创建时是 <see cref="CUIState.Unbuilt"/>（不会因此创建）。</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> 没有注册。</exception>
        public CUIState GetState(string name) => CUIManager.Created(name)?.State ?? CUIState.Unbuilt;
    }
}
