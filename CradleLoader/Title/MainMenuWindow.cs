using System;

namespace CradleLoader.Title
{
    /// <summary>
    /// Describes a window opened by a main menu button; register it with <see cref="MainMenuAPI.AddWindowButton"/>.
    /// While the window is open the title menu ignores clicks and the bottom shows the OK/Cancel button bar and control hint line; once <see cref="IsOpen"/> becomes false the menu returns to normal.
    /// Text properties (<see cref="SubmitLabel"/>, <see cref="CancelLabel"/>, <see cref="Hint"/>) are resolved through <see cref="Localization.LocalizationAPI.Text"/> each time they are shown;
    /// write <c>&amp;&amp;key</c> to follow the game language (a vanilla key or a key from the mod's <c>.clang</c>).
    /// </summary>
    public sealed class MainMenuWindow
    {
        /// <summary>Default OK button text: the game's own "OK".</summary>
        internal const string DefaultSubmitLabel = "&&Submit";

        /// <summary>Default Cancel button text: the game's own "Cancel".</summary>
        internal const string DefaultCancelLabel = "&&Cancel";

        /// <summary>Describes a window with the three required callbacks; set the OK button, text and hint line through properties.</summary>
        /// <param name="open">Opens the window after the button is clicked</param>
        /// <param name="isOpen">Whether the window is still open; polled every frame, and the title menu returns to normal when it returns false</param>
        /// <param name="onCancel">Cancel: called when the player presses the game's cancel key or clicks the bottom "Cancel" button; it should usually close the window</param>
        /// <exception cref="ArgumentNullException">Any argument is null</exception>
        public MainMenuWindow(Action open, Func<bool> isOpen, Action onCancel)
        {
            Open = open ?? throw new ArgumentNullException(nameof(open));
            IsOpen = isOpen ?? throw new ArgumentNullException(nameof(isOpen));
            OnCancel = onCancel ?? throw new ArgumentNullException(nameof(onCancel));
        }

        /// <summary>Opens the window after the button is clicked.</summary>
        public Action Open { get; }

        /// <summary>Whether the window is still open; polled every frame, and the title menu returns to normal when it returns false.</summary>
        public Func<bool> IsOpen { get; }

        /// <summary>Callback shared by the cancel key and the bottom "Cancel" button.</summary>
        public Action OnCancel { get; }

        /// <summary>Click callback of the bottom "OK" button; null (default) hides the OK button.</summary>
        public Action OnSubmit { get; set; }

        /// <summary>Text of the bottom "OK" button; null (default) uses the game's own "OK".</summary>
        public string SubmitLabel { get; set; }

        /// <summary>Text of the bottom "Cancel" button; null (default) uses the game's own "Cancel".</summary>
        public string CancelLabel { get; set; }

        /// <summary>Bottom control hint line; null (default) builds it from the OK/Cancel buttons (key icon + button text).</summary>
        public string Hint { get; set; }

        /// <summary>Hides the bottom "Cancel" button (the cancel key still works); only for <see cref="UI.MainMenuCuiFacade"/> to support its <c>cancelLabel: null</c>.</summary>
        internal bool HideCancelButton { get; set; }
    }
}
