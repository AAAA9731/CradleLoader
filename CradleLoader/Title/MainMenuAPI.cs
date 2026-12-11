using System;
using System.Collections.Generic;
using nel.title;
using XX;
using CradleLoader.Infra;

namespace CradleLoader.Title
{
    /// <summary>
    /// Title-screen main menu buttons, from <see cref="CLAPI.MainMenu"/>. Use <see cref="AddButton"/> for plain buttons;
    /// for a button that opens a window use <see cref="AddWindowButton"/>, which wires up the title state machine, cancel key, bottom button bar and hint line.
    /// </summary>
    public sealed class MainMenuAPI
    {
        // Terms: name is the button name given by the caller; key is the actual button key after ResolveKey(name).
        // All tables indexed by button use the key.

        /// <summary>Aliases of vanilla buttons, resolved to vanilla button keys; used for duplicate checks (these names cannot be registered).</summary>
        static readonly Dictionary<string, string> reservedKeyMap = new()
        {
            ["startgame"] = "&&btn_new_game",
            ["continue"] = "&&btn_continue",
            ["settings"] = "&&btn_option",
            ["quit"] = "&&btn_quit",
        };

        /// <summary>Vanilla button keys and initial order, same as vanilla <c>SceneTitleTemp.Atop_btn_keys</c>.</summary>
        static readonly string[] vanillaButtonKeys = ["&&btn_new_game", "&&btn_continue", "&&btn_option", "&&btn_quit"];

        /// <summary>The game hardcodes indices 0/1 as "New Game" and "Continue" (e.g. the default selection on entering the menu); new buttons cannot go before them.</summary>
        const int FirstInsertableIndex = 2;

        readonly List<string> buttonKeys = [.. vanillaButtonKeys];
        readonly Dictionary<string, Action> callbacks = [];

        internal MainMenuAPI() { }

        /// <summary>Adds a button to the main menu.</summary>
        /// <param name="name">Button name; write <c>&amp;&amp;key</c> to show it in the current language (the game's own buttons do the same); the key may only contain letters, digits and underscores</param>
        /// <param name="onClick">Callback when the button is clicked</param>
        /// <param name="insertIndex">Insert position: -1 (default) appends at the end; otherwise 2 up to the current button count (cannot insert before the game's two hardcoded first buttons)</param>
        /// <exception cref="ArgumentException">The name is empty</exception>
        /// <exception cref="ArgumentNullException"><paramref name="onClick"/> is null</exception>
        /// <exception cref="ArgumentOutOfRangeException">Invalid insert position</exception>
        /// <exception cref="InvalidOperationException">The name is already used by a registered button or a vanilla button</exception>
        public void AddButton(string name, Action onClick, int insertIndex = -1)
        {
            if (onClick == null)
            {
                throw new ArgumentNullException(nameof(onClick));
            }

            string key = ValidateNewButton(name, insertIndex);
            InsertButton(key, onClick, insertIndex);
        }

        /// <summary>
        /// Adds a main menu button that opens a window. While the window is open the title menu ignores clicks, and the bottom shows the OK/Cancel button bar and hint line described by <paramref name="window"/>;
        /// when the player presses the game's cancel key (follows rebinding and gamepad; not while typing) or clicks "Cancel", <see cref="MainMenuWindow.OnCancel"/> is called;
        /// once <see cref="MainMenuWindow.IsOpen"/> becomes false the menu returns to normal.
        /// </summary>
        /// <param name="name">Button name, same rules as <see cref="AddButton"/></param>
        /// <param name="window">Window description</param>
        /// <param name="insertIndex">Insert position, same rules as <see cref="AddButton"/></param>
        /// <exception cref="ArgumentNullException"><paramref name="window"/> is null</exception>
        /// <exception cref="ArgumentException">Same as <see cref="AddButton"/></exception>
        /// <exception cref="ArgumentOutOfRangeException">Same as <see cref="AddButton"/></exception>
        /// <exception cref="InvalidOperationException">Same as <see cref="AddButton"/></exception>
        public void AddWindowButton(string name, MainMenuWindow window, int insertIndex = -1)
        {
            if (window == null)
            {
                throw new ArgumentNullException(nameof(window));
            }

            string key = ValidateNewButton(name, insertIndex);
            windows.Add(key, new WindowEntry(window, (SceneTitleTemp.STATE)nextStateSeed--));
            InsertButton(key, () => OpenWindow(key), insertIndex);
        }

        /// <summary>Resolves a button name to the key written into the game's button array and used for localization lookup.</summary>
        static string ResolveKey(string name)
        {
            return reservedKeyMap.TryGetValue(name, out string key) ? key : name;
        }

        /// <summary>Validates everything before changing anything, so an exception never leaves a half-registered button. Returns the resolved button key.</summary>
        string ValidateNewButton(string name, int insertIndex)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException("Main menu button name cannot be empty", nameof(name));
            }

            if (insertIndex != -1 && (insertIndex < FirstInsertableIndex || insertIndex > buttonKeys.Count))
            {
                string message = $"Main menu button \"{name}\" has an illegal insert index {insertIndex}; "
                                 + $"use -1 to append or {FirstInsertableIndex}..{buttonKeys.Count}.";
                Errors.ErrorLog.ReportContent(null, $"[CradleLoader] {message} The button was not added.");
                throw new ArgumentOutOfRangeException(nameof(insertIndex), insertIndex, message);
            }

            string key = ResolveKey(name);
            if (buttonKeys.Contains(key))
            {
                string message = $"A main menu button named \"{name}\" already exists.";
                Errors.ErrorLog.ReportContent(null, $"[CradleLoader] {message} The button was not added.");
                throw new InvalidOperationException(message);
            }

            return key;
        }

        void InsertButton(string key, Action onClick, int insertIndex)
        {
            if (insertIndex == -1)
            {
                buttonKeys.Add(key);
            }
            else
            {
                buttonKeys.Insert(insertIndex, key);
            }
            callbacks.Add(key, onClick);
        }

        /// <summary>Builds the key list written into the game's button array, in current registration order.</summary>
        internal string[] BuildButtonKeys()
        {
            return buttonKeys.ToArray();
        }

        /// <summary>Gets the registered callback for an actual button key.</summary>
        internal bool TryGetCallback(string key, out Action callback)
        {
            return callbacks.TryGetValue(key, out callback);
        }

        // ================== Title state machine integration ==================
        // Each window button gets its own STATE sentinel value (negative), borrowing the game's state machine to stop the title menu
        // from responding to clicks while the window is open. Switching must go through the changeState method rather than writing the field,
        // because hiding/showing the button row is a side effect of changeState's tail.

        /// <summary>Window description and dedicated state value registered for a window button.</summary>
        readonly struct WindowEntry
        {
            internal WindowEntry(MainMenuWindow window, SceneTitleTemp.STATE state)
            {
                Window = window;
                State = state;
            }

            internal MainMenuWindow Window { get; }

            internal SceneTitleTemp.STATE State { get; }
        }

        readonly Dictionary<string, WindowEntry> windows = [];
        int nextStateSeed = -9000;

        /// <summary>Current title scene instance, written by Patch_SceneTitleTemp_initButtons when the scene initializes.</summary>
        internal SceneTitleTemp Current { get; set; }

        /// <summary>Key of the button whose window is open; null means the menu is in the normal (TOP) state.</summary>
        internal string CurrentOpenButton { get; private set; }

        /// <summary>Whether the button bar is temporarily hidden by <see cref="SuppressCommandBar"/>, and the hint line shown meanwhile.</summary>
        bool commandBarSuppressed;
        string suppressedHint;

        /// <summary>Click callback of a window button: switches to its dedicated state, shows the button bar and hint line, then opens the window.</summary>
        void OpenWindow(string key)
        {
            WindowEntry entry = windows[key];
            CurrentOpenButton = key;
            commandBarSuppressed = false;
            suppressedHint = null;
            TrySetState(entry.State);
            ApplyCommandBarAndHint();

            // Exceptions are reported by the button click dispatcher; if the window did not open, IsOpen is false next frame and the menu returns to normal.
            entry.Window.Open();
        }

        /// <summary>Called every frame by <c>Patch_SceneTitleTemp_runIRD</c> while a window is open: returns to normal if the window closed, otherwise forwards the cancel key to it.</summary>
        internal void PollOpenWindow()
        {
            if (CurrentOpenButton == null || !windows.TryGetValue(CurrentOpenButton, out WindowEntry entry))
            {
                return;
            }

            MainMenuWindow window = entry.Window;
            string key = CurrentOpenButton;

            // A throwing probe counts as "closed": otherwise it throws every frame and the menu never comes back.
            if (!CLAPI.Errors.Guard(window.IsOpen, false, $"checking whether the window of main menu button \"{key}\" is open"))
            {
                ReturnToTop();
                return;
            }

            if (IsCancelInputPressed())
            {
                CLAPI.Errors.Guard(window.OnCancel, $"the cancel handler of main menu button \"{key}\"");
            }
        }

        /// <summary>
        /// Whether the player pressed cancel this frame: uses <c>IN.isCancelPD()</c> like the vanilla title menu (keyboard X / Esc and gamepad, follows rebinding);
        /// not counted while focus is in text input mode (see <see cref="InputFocus"/>), or while a CUI confirm dialog is open (or just used the cancel key this frame); the cancel key belongs to the dialog.
        /// </summary>
        static bool IsCancelInputPressed()
        {
            return !InputFocus.IsTyping && !UI.CuiDialog.HoldsCancel && IN.isCancelPD();
        }

        /// <summary>Runs the vanilla "Quit Game" flow (same path as the title menu's quit button). Clears <see cref="CurrentOpenButton"/> first, otherwise the per-frame window-closed check switches the state back to TOP and overrides QUIT; falls back to calling <c>IN.quitGame()</c> directly when the scene is not initialized or the switch fails.</summary>
        internal void QuitGame()
        {
            CurrentOpenButton = null;
            if (Current == null || !TrySetState(SceneTitleTemp.STATE.QUIT))
            {
                IN.quitGame();
            }
        }

        internal bool StartGame()
        {
            bool switched = TrySetState(SceneTitleTemp.STATE.START_GAME);
            if (!switched && Current?.state != SceneTitleTemp.STATE.START_GAME) return false;
            CurrentOpenButton = null;
            commandBarSuppressed = false;
            suppressedHint = null;
            return switched;
        }

        /// <summary>Switches the title state machine back to TOP and clears <see cref="CurrentOpenButton"/>.</summary>
        internal void ReturnToTop()
        {
            CurrentOpenButton = null;
            commandBarSuppressed = false;
            suppressedHint = null;
            // changeState(TOP) already hides DsBlack and restores the hint text; do not call remakeSumitCancelButton(false,false) again,
            // it would show the just-hidden DsBlack again.
            TrySetState(SceneTitleTemp.STATE.TOP);
        }

        /// <summary>Switches the title state machine; returns whether it actually switched (an uninitialized scene or a throwing changeState count as failure).</summary>
        bool TrySetState(SceneTitleTemp.STATE state)
        {
            if (Current == null)
            {
                return false;
            }

            try
            {
                Current.changeState(state);
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] SceneTitleTemp.changeState call failed; ignored: {ex.Message}");
                return false;
            }
        }

        // ================== OK/Cancel button bar + control hint line (scene side: TitleCommandBar) ==================

        /// <summary>
        /// Temporarily hides the current window's bottom button bar and sets the hint line to <paramref name="hint"/> (display text, not resolved);
        /// for a confirm dialog with its own buttons opened inside the window, so two button pairs do not sit side by side. <see cref="RestoreCommandBar"/> restores it; closing the window restores it automatically.
        /// </summary>
        internal void SuppressCommandBar(string hint)
        {
            if (CurrentOpenButton == null)
            {
                return;
            }

            commandBarSuppressed = true;
            suppressedHint = hint;
            ApplyCommandBarAndHint();
        }

        /// <summary>Restores the button bar and hint line hidden by <see cref="SuppressCommandBar"/>.</summary>
        internal void RestoreCommandBar()
        {
            if (!commandBarSuppressed)
            {
                return;
            }

            commandBarSuppressed = false;
            suppressedHint = null;
            if (CurrentOpenButton != null)
            {
                ApplyCommandBarAndHint();
            }
        }

        /// <summary>Shows the button bar and hint line for the open window; text is resolved now, following a language the player may have switched to.</summary>
        void ApplyCommandBarAndHint()
        {
            if (CurrentOpenButton == null || !windows.TryGetValue(CurrentOpenButton, out WindowEntry entry))
            {
                return;
            }

            if (commandBarSuppressed)
            {
                // default has Visible = false; neither side shows.
                TitleCommandBar.Apply(Current, default, default, suppressedHint);
                return;
            }

            MainMenuWindow window = entry.Window;
            string submitText = window.OnSubmit != null
                ? CLAPI.Localization.Text(window.SubmitLabel ?? MainMenuWindow.DefaultSubmitLabel)
                : null;
            string cancelText = window.HideCancelButton
                ? null
                : CLAPI.Localization.Text(window.CancelLabel ?? MainMenuWindow.DefaultCancelLabel);

            TitleCommandBar.Side submit = submitText != null ? new TitleCommandBar.Side(submitText, window.OnSubmit, true) : default;
            TitleCommandBar.Side cancel = cancelText != null ? new TitleCommandBar.Side(cancelText, window.OnCancel, true) : default;
            string hint = window.Hint != null ? CLAPI.Localization.Text(window.Hint) : DefaultHint(submitText, cancelText);
            TitleCommandBar.Apply(Current, submit, cancel, hint);
        }

        /// <summary>Builds the hint line from the shown OK/Cancel buttons (key icon + button text).</summary>
        static string DefaultHint(string submitText, string cancelText)
        {
            string submitHint = submitText != null ? $"{KeyHint.Submit} {submitText}   " : "";
            string cancelHint = cancelText != null ? $"{KeyHint.Cancel} {cancelText}" : "";
            return submitHint + cancelHint;
        }
    }
}
