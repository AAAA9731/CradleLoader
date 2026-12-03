using System;
using CradleLoader.Title;

namespace CradleLoader.UI
{
    /// <summary>
    /// 把标题画面按钮（<see cref="CLAPI.MainMenu"/>）接到 CUI 上：点击打开 CUI，取消键关闭，标题画面的进入、退出由 <see cref="MainMenuAPI.AddWindowButton"/> 负责。
    /// 文案参数和 <see cref="MainMenuWindow"/> 的同名属性一样，在显示时才求值（可以写 <c>&amp;&amp;key</c>）。
    /// </summary>
    public sealed class MainMenuCuiFacade
    {
        internal MainMenuCuiFacade() { }

        /// <summary>在标题画面加一个按钮，点击后显示按名字注册的 CUI。</summary>
        /// <param name="name">按钮名称，规则与 <see cref="MainMenuAPI.AddButton"/> 一致。</param>
        /// <param name="cuiName">目标 CUI 的 <see cref="ICUI.Name"/>，必须已经注册。</param>
        /// <param name="insertIndex">添加位置，规则与 <see cref="MainMenuAPI.AddButton"/> 一致。</param>
        /// <param name="submitLabel">底部确定按钮的文案；为 null（默认）时不显示确定按钮。</param>
        /// <param name="onSubmit">确定按钮的回调，只在 <paramref name="submitLabel"/> 非 null 时用到。</param>
        /// <param name="cancelLabel">底部取消按钮的文案；默认是原版的"取消"，传 null 不显示取消按钮（取消键仍然有效）。</param>
        /// <param name="onCancel">取消键和取消按钮的回调；为 null（默认）时隐藏这个 CUI。</param>
        /// <param name="hint">底部操作提示；为 null（默认）时按有没有确定、取消按钮给默认提示。</param>
        /// <exception cref="ArgumentException"><paramref name="cuiName"/> 没有注册。</exception>
        public void AddButton(
            string name,
            string cuiName,
            int insertIndex = -1,
            string submitLabel = null,
            Action onSubmit = null,
            string cancelLabel = MainMenuWindow.DefaultCancelLabel,
            Action onCancel = null,
            string hint = null)
        {
            if (!UIAPI.Cui.TryGet(cuiName ?? string.Empty, out CUIRuntime cui))
            {
                throw new ArgumentException($"\"{cuiName}\" is not a registered CUI", nameof(cuiName));
            }

            AddButton(name, cui, insertIndex, submitLabel, onSubmit, cancelLabel, onCancel, hint);
        }

        /// <summary>在标题画面加一个按钮，点击后显示指定的 CUI 运行时实例。参数同上。</summary>
        public void AddButton(
            string name,
            CUIRuntime cui,
            int insertIndex = -1,
            string submitLabel = null,
            Action onSubmit = null,
            string cancelLabel = MainMenuWindow.DefaultCancelLabel,
            Action onCancel = null,
            string hint = null)
        {
            if (cui == null)
            {
                throw new ArgumentNullException(nameof(cui));
            }

            var window = new MainMenuWindow(() => cui.Show(), () => cui.State == CUIState.Shown, onCancel ?? (() => cui.Hide()))
            {
                // 给了确定文案就显示确定按钮，没给回调时点了什么也不做。
                OnSubmit = submitLabel != null ? onSubmit ?? (() => { }) : null,
                SubmitLabel = submitLabel,
                CancelLabel = cancelLabel,
                Hint = hint,
                HideCancelButton = cancelLabel == null,
            };

            CLAPI.MainMenu.AddWindowButton(name, window, insertIndex);
        }

        /// <summary>在标题画面加一个按钮，点击后显示 <paramref name="cui"/>；它还没按名字注册时自动注册。</summary>
        /// <param name="name">按钮名称，规则与 <see cref="MainMenuAPI.AddButton"/> 一致。</param>
        /// <param name="cui">要显示的 CUI。</param>
        /// <param name="insertIndex">添加位置，规则与 <see cref="MainMenuAPI.AddButton"/> 一致。</param>
        /// <returns>这个 CUI 的运行时实例。</returns>
        public CUIRuntime AddButton(string name, ICUI cui, int insertIndex = -1)
        {
            if (cui == null)
            {
                throw new ArgumentNullException(nameof(cui));
            }

            CUIRuntime runtime = UIAPI.Cui.TryGet(cui.Name, out CUIRuntime existing) ? existing : UIAPI.Cui.Register(cui);
            AddButton(name, runtime, insertIndex);
            return runtime;
        }
    }
}
