using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>
    /// 键盘焦点机制：焦点处于文字输入模式时，字母键 Z（确定）和 X（取消）是在打字，不当作操作键。
    /// 自己读 Z/X 的界面代码都应走这里，而不是直接 <c>Input.GetKeyDown</c>。
    /// </summary>
    public static class InputFocus
    {
        /// <summary>
        /// 焦点当前是否处于文字输入模式。直接用原版的判定 <c>LabeledInputField.focus_exist</c>：有输入框获得焦点，
        /// 以及失焦后的几帧余量（结束输入的那一下按键不会顺带触发操作）；原版 <c>IN.getKD</c> 挡热键用的也是它。
        /// CradleLoader 的搜索栏、设置里的文本项都是原版输入框，自动算在内。
        /// </summary>
        public static bool IsTyping => LabeledInputField.focus_exist;

        /// <summary>本帧按下了确定键 Z，且焦点不处于输入模式。</summary>
        public static bool IsSubmitKeyPressed() => !IsTyping && Input.GetKeyDown(KeyCode.Z);

        /// <summary>本帧按下了取消键 X，且焦点不处于输入模式。</summary>
        public static bool IsCancelKeyPressed() => !IsTyping && Input.GetKeyDown(KeyCode.X);
    }
}
