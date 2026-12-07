using System;
using UnityEngine.InputSystem;

namespace CradleLoader.Infra
{
    /// <summary>
    /// Callback at the moment a keyboard key is pressed. Attached to an Input System button action: it fires on the spot when the game calls
    /// <c>InputSystem.Update()</c> in <c>IN.run</c> to process input events, without polling <c>wasPressedThisFrame</c>/<c>GetKeyDown</c> every frame.
    /// Handlers are queued in the callback queue and run at the common dispatch point. Unity main thread only.
    /// Key presses do not count while a vanilla input field has focus (<see cref="InputFocus.IsTyping"/>), the same rule the game's <c>IN.getKD</c> uses to block hotkeys.
    /// </summary>
    internal static class KeyPressHook
    {
        /// <param name="key">Key to listen for.</param>
        /// <param name="onPressed">Handler queued in the callback queue on press.</param>
        /// <returns>Dispose to stop listening.</returns>
        internal static IDisposable Subscribe(Key key, Action onPressed)
        {
            if (onPressed == null)
            {
                throw new ArgumentNullException(nameof(onPressed));
            }

            var action = new InputAction(type: InputActionType.Button, binding: "<Keyboard>/" + ControlName(key));
            action.performed += _ =>
            {
                if (InputFocus.IsTyping)
                {
                    return;
                }

                CallbackRuntime.Enqueue(onPressed);
            };
            action.Enable();
            return new Subscription(action);
        }

        /// <summary>Converts a <see cref="Key"/> name to a keyboard control name: first letter lowercase (<c>F11</c> → <c>f11</c>, <c>LeftCtrl</c> → <c>leftCtrl</c>), and digit keys drop the <c>Digit</c> prefix.</summary>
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
