using XX;

namespace CradleLoader.Infra
{
    /// <summary>
    /// 键盘焦点机制：焦点处于文字输入模式时，按键是在打字，不当作操作键。
    /// 界面代码读操作键一律用原版输入（<c>IN.isSubmit</c>、<c>IN.isCancelPD</c> 等，跟随玩家改键），再用 <see cref="IsTyping"/> 挡掉打字时的按键，
    /// 不直接读 <c>Input.GetKeyDown</c> 的固定按键。
    /// </summary>
    public static class InputFocus
    {
        /// <summary>
        /// 焦点当前是否处于文字输入模式。直接用原版的判定 <c>LabeledInputField.focus_exist</c>：有输入框获得焦点，
        /// 以及失焦后的几帧余量（结束输入的那一下按键不会顺带触发操作）；原版 <c>IN.getKD</c> 挡热键用的也是它。
        /// CradleLoader 的搜索栏、设置里的文本项都是原版输入框，自动算在内。
        /// </summary>
        public static bool IsTyping => LabeledInputField.focus_exist;
    }
}
