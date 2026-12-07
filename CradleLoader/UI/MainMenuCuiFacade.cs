using System;
using CradleLoader.Title;

namespace CradleLoader.UI
{
    /// <summary>
    /// Connects title screen buttons (<see cref="CLAPI.MainMenu"/>) to CUIs: a click opens the CUI and the cancel key closes it; entering and leaving the title screen is handled by <see cref="MainMenuAPI.AddWindowButton"/>.
    /// Text parameters work like the same-named properties of <see cref="MainMenuWindow"/>, evaluated when shown (may be <c>&amp;&amp;key</c>).
    /// </summary>
    public sealed class MainMenuCuiFacade
    {
        internal MainMenuCuiFacade() { }

        /// <summary>Adds a title screen button that shows the CUI registered under a name; looked up on the first click (an auto-registered one is created then).</summary>
        /// <param name="name">Button name, same rules as <see cref="MainMenuAPI.AddButton"/>.</param>
        /// <param name="cuiName">The target CUI's <see cref="ICUI.Name"/> (<c>mod Id/file name</c>); must be registered.</param>
        /// <param name="insertIndex">Insert position, same rules as <see cref="MainMenuAPI.AddButton"/>.</param>
        /// <param name="submitLabel">Text of the bottom OK button; when null (default), no OK button is shown.</param>
        /// <param name="onSubmit">Callback of the OK button; used only when <paramref name="submitLabel"/> is not null.</param>
        /// <param name="cancelLabel">Text of the bottom Cancel button; defaults to the game's "Cancel"; null shows no Cancel button (the cancel key still works).</param>
        /// <param name="onCancel">Callback for the cancel key and Cancel button; when null (default), hides this CUI.</param>
        /// <param name="hint">Bottom key hint; when null (default), a default hint based on which of OK and Cancel are shown.</param>
        /// <exception cref="ArgumentException"><paramref name="cuiName"/> is not registered.</exception>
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
            if (!CUIManager.IsRegistered(cuiName))
            {
                throw new ArgumentException(CUIManager.NotRegistered(cuiName), nameof(cuiName));
            }

            // After Close the name may map to a new instance, so look it up again once destroyed.
            CUIRuntime cui = null;
            CUIRuntime Runtime() => cui == null || cui.State == CUIState.Destroyed ? cui = CUIManager.Get(cuiName) : cui;
            AddWindowButton(name, () => Runtime().Show(), () => cui != null && cui.State == CUIState.Shown, () => cui?.Hide(),
                insertIndex, submitLabel, onSubmit, cancelLabel, onCancel, hint);
        }

        /// <summary>Adds a title screen button that shows the given CUI runtime instance. Parameters as above.</summary>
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

            AddWindowButton(name, () => cui.Show(), () => cui.State == CUIState.Shown, () => cui.Hide(),
                insertIndex, submitLabel, onSubmit, cancelLabel, onCancel, hint);
        }

        private static void AddWindowButton(
            string name, Action show, Func<bool> isShown, Action hide,
            int insertIndex, string submitLabel, Action onSubmit, string cancelLabel, Action onCancel, string hint)
        {
            var window = new MainMenuWindow(show, isShown, onCancel ?? hide)
            {
                // With OK text given the OK button is shown; without a callback a click does nothing.
                OnSubmit = submitLabel != null ? onSubmit ?? (() => { }) : null,
                SubmitLabel = submitLabel,
                CancelLabel = cancelLabel,
                Hint = hint,
                HideCancelButton = cancelLabel == null,
            };

            CLAPI.MainMenu.AddWindowButton(name, window, insertIndex);
        }

        /// <summary>
        /// Adds a title screen button that shows the given <paramref name="cui"/> instance. Also registers it by name if the name is not taken yet;
        /// if another instance already has the name (such as the auto-registered one), it is not registered and the button still shows this instance.
        /// </summary>
        /// <param name="name">Button name, same rules as <see cref="MainMenuAPI.AddButton"/>.</param>
        /// <param name="cui">The CUI to show.</param>
        /// <param name="insertIndex">Insert position, same rules as <see cref="MainMenuAPI.AddButton"/>.</param>
        /// <returns>This CUI's runtime instance.</returns>
        public CUIRuntime AddButton(string name, ICUI cui, int insertIndex = -1)
        {
            if (cui == null)
            {
                throw new ArgumentNullException(nameof(cui));
            }

            CUIRuntime existing = CUIRuntime.Of(cui);
            CUIRuntime runtime = existing != null && existing.State != CUIState.Destroyed
                ? existing
                : UIAPI.Cui.IsRegistered(cui.Name) ? new CUIRuntime(cui) : UIAPI.Cui.Register(cui);
            AddButton(name, runtime, insertIndex);
            return runtime;
        }
    }
}
