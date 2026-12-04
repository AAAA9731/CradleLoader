using nel;

namespace CradleLoader.UI
{
    /// <summary>一个用 .cui 写的界面（CradleToolkit 生成）。标上 <see cref="CUIAutoRegistrationAttribute"/> 的自动按名字注册。</summary>
    public interface ICUI
    {
        /// <summary>按名字共享时用的名字，不能和别的 CUI 重复。生成代码是 <c>模组 Id/文件名</c>（<see cref="CuiRegistry.NameFor"/>）。</summary>
        string Name { get; }

        /// <summary>在 <paramref name="source"/> 里建窗口。接到 ESC 菜单分类时不调用。</summary>
        UiBoxDesigner GetUIWindow(UiBoxDesignerFamily source);

        /// <summary>往窗口里填控件；每次构建都调用，包括切换语言后的重建。</summary>
        void BuildUI(UiBoxDesigner designer);
    }
}
