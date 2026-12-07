using XX;

namespace CradleLoader.Infra
{
    /// <summary>
    /// Keyboard focus: while focus is in text input mode, key presses are typing, not action keys.
    /// UI code reads action keys through the game's input (<c>IN.isSubmit</c>, <c>IN.isCancelPD</c>, etc., following the player's key bindings) and uses <see cref="IsTyping"/> to block key presses while typing,
    /// instead of reading fixed keys with <c>Input.GetKeyDown</c>.
    /// </summary>
    public static class InputFocus
    {
        /// <summary>
        /// Whether focus is currently in text input mode. Uses the game's own check <c>LabeledInputField.focus_exist</c> directly: an input field has focus,
        /// plus a few frames of slack after losing focus (the key that ends input does not also trigger an action); the game's <c>IN.getKD</c> uses it to block hotkeys too.
        /// CradleLoader's search bars and text settings are vanilla input fields, so they are covered automatically.
        /// </summary>
        public static bool IsTyping => LabeledInputField.focus_exist;
    }
}
