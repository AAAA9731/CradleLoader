using System;

namespace CradleLoader.Title
{
    /// <summary>
    /// 描述主菜单按钮打开的一个窗口，交给 <see cref="MainMenuAPI.AddWindowButton"/> 登记。
    /// 窗口打开期间标题菜单不响应点击，底部显示确定/取消按钮条与操作提示行；<see cref="IsOpen"/> 变为 false 后菜单自动归位。
    /// 文案类属性（<see cref="SubmitLabel"/>、<see cref="CancelLabel"/>、<see cref="Hint"/>）在每次显示时经 <see cref="Localization.LocalizationAPI.Text"/> 解析，
    /// 写 <c>&amp;&amp;key</c> 即可跟随游戏语言（原版的 key 或模组 <c>.plang</c> 里的 key 都行）。
    /// </summary>
    public sealed class MainMenuWindow
    {
        /// <summary>确定按钮的默认文案：游戏自带的"确定"。</summary>
        internal const string DefaultSubmitLabel = "&&Submit";

        /// <summary>取消按钮的默认文案：游戏自带的"取消"。</summary>
        internal const string DefaultCancelLabel = "&&Cancel";

        /// <param name="open">点下按钮后打开窗口</param>
        /// <param name="isOpen">窗口是否仍打开；每帧探测，返回 false 时标题菜单归位</param>
        /// <param name="onCancel">取消：玩家按下游戏的取消键，或点底部"取消"按钮时调用；通常应关闭窗口</param>
        /// <exception cref="ArgumentNullException">任一参数为 null</exception>
        public MainMenuWindow(Action open, Func<bool> isOpen, Action onCancel)
        {
            Open = open ?? throw new ArgumentNullException(nameof(open));
            IsOpen = isOpen ?? throw new ArgumentNullException(nameof(isOpen));
            OnCancel = onCancel ?? throw new ArgumentNullException(nameof(onCancel));
        }

        /// <summary>点下按钮后打开窗口。</summary>
        public Action Open { get; }

        /// <summary>窗口是否仍打开；每帧探测，返回 false 时标题菜单归位。</summary>
        public Func<bool> IsOpen { get; }

        /// <summary>取消键与底部"取消"按钮共用的回调。</summary>
        public Action OnCancel { get; }

        /// <summary>底部"确定"按钮的点击回调；为 null（默认）则不显示确定按钮。</summary>
        public Action OnSubmit { get; set; }

        /// <summary>底部"确定"按钮的文案；为 null（默认）用游戏自带的"确定"。</summary>
        public string SubmitLabel { get; set; }

        /// <summary>底部"取消"按钮的文案；为 null（默认）用游戏自带的"取消"。</summary>
        public string CancelLabel { get; set; }

        /// <summary>底部操作提示行；为 null（默认）按确定/取消按钮自动拼出（键位图标 + 按钮文案）。</summary>
        public string Hint { get; set; }

        /// <summary>不显示底部"取消"按钮（取消键仍然有效）；只给 <see cref="UI.MainMenuPuiFacade"/> 兼容它的 <c>cancelLabel: null</c>。</summary>
        internal bool HideCancelButton { get; set; }

        /// <summary>窗口自己处理取消键，主菜单不再把取消键转给 <see cref="OnCancel"/>；PUI 状态机自带取消键处理，避免一次按键退两级。</summary>
        internal bool CancelInputHandledByWindow { get; set; }
    }
}
