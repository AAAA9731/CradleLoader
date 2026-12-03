using System;
using UnityEngine.InputSystem;
using CradleLoader.UI;

namespace CradleLoader.Infra
{
    /// <summary>
    /// 键盘按键"按下那一刻"的回调。挂在 Input System 的按钮动作上：原版在 <c>IN.run</c> 里调
    /// <c>InputSystem.Update()</c> 处理输入事件时当场触发，不用每帧查 <c>wasPressedThisFrame</c>/<c>GetKeyDown</c>。
    /// 处理函数排进回调队列，在统一的派发点执行。只在 Unity 主线程使用。
    /// </summary>
    internal static class KeyPressHook
    {
        /// <param name="key">要听的键。</param>
        /// <param name="onPressed">按下时排进回调队列的处理函数。</param>
        /// <param name="skipWhileTyping">有原版输入框正在获得焦点时（<see cref="InputFocus.IsTyping"/>）不算，与原版 <c>IN.getKD</c> 挡热键的规则相同。</param>
        /// <returns>释放即停止监听。</returns>
        internal static IDisposable Subscribe(Key key, Action onPressed, bool skipWhileTyping = true)
        {
            if (onPressed == null)
            {
                throw new ArgumentNullException(nameof(onPressed));
            }

            var action = new InputAction(type: InputActionType.Button, binding: "<Keyboard>/" + ControlName(key));
            action.performed += _ =>
            {
                if (skipWhileTyping && InputFocus.IsTyping)
                {
                    return;
                }

                CallbackRuntime.Enqueue(onPressed);
            };
            action.Enable();
            return new Subscription(action);
        }

        /// <summary><see cref="Key"/> 的名字转成键盘控件名：首字母小写（<c>F11</c> → <c>f11</c>，<c>LeftCtrl</c> → <c>leftCtrl</c>），数字键去掉 <c>Digit</c> 前缀。</summary>
        static string ControlName(Key key)
        {
            string name = key.ToString();
            if (name.StartsWith("Digit", StringComparison.Ordinal) && name.Length == 6)
            {
                return name.Substring(5);
            }

            return char.ToLowerInvariant(name[0]) + name.Substring(1);
        }

        sealed class Subscription : IDisposable
        {
            InputAction action;

            internal Subscription(InputAction action) => this.action = action;

            public void Dispose()
            {
                InputAction current = action;
                action = null;
                if (current == null)
                {
                    return;
                }

                current.Disable();
                current.Dispose();
            }
        }
    }
}
