using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CradleLoader.Infra;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>
    /// The runtime instance of an <see cref="ICUI"/>: owns its GameObject and handles build, show, hide and destroy.
    /// Built on the first <see cref="Show"/>; text is evaluated at build time and rebuilt after a language change (see <see cref="RefreshAllForLocaleChange"/>).
    /// </summary>
    public class CUIRuntime
    {
        private static readonly ConditionalWeakTable<ICUI, CUIRuntime> handlerIndex = new ConditionalWeakTable<ICUI, CUIRuntime>();

        // Shown CUIs ordered by when they were shown (or focused); the last is frontmost. The game's GUI sorts by z, and ties have no defined order,
        // so each host gets a z slot: the step is larger than the 0.05 that canvases and custom controls take forward inside a window, and slots × step is less than the dialog's CuiDialogLift.
        private static readonly List<CUIRuntime> stacking = new List<CUIRuntime>();
        private const float StackStep = 0.06f;
        private const int StackSlots = 4;

        // A language change must enumerate all instances; ConditionalWeakTable cannot be enumerated, so a weak-reference list is kept too, pruning collected entries while scanning.
        private static readonly List<WeakReference<CUIRuntime>> liveInstances = new List<WeakReference<CUIRuntime>>();

        /// <summary>The <see cref="ICUI"/> of this runtime instance; an <see cref="ICUI"/> has at most one runtime instance.</summary>
        public ICUI Handler { get; }

        /// <summary>Current lifecycle state; starts as <see cref="CUIState.Unbuilt"/>.</summary>
        public CUIState State { get; private set; } = CUIState.Unbuilt;

        private GameObject host;
        private UiBoxDesignerFamily family;
        private UiBoxDesigner window;

        /// <summary>The built window; null when not built.</summary>
        internal UiBoxDesigner Window => window;

        private bool holdsUiInput;
        private string uiInputKey;

        /// <summary>
        /// While true and the window is shown, the game treats a UI as being in use (<c>IN.FlgUiUse</c>): the mouse can hover and click the window and the pad's sticks
        /// move the selection even when no game menu is open, for example over the running game or over a world the mod has stopped. Off by default, because the game
        /// and other mods read the same flag as "a menu is open"; leave it off for HUD-like windows.
        /// </summary>
        public bool HoldsUiInput
        {
            get => holdsUiInput;
            set
            {
                holdsUiInput = value;
                FineUiInput();
            }
        }

        private void FineUiInput()
        {
            bool want = holdsUiInput && State == CUIState.Shown;
            if (want == (uiInputKey != null) || IN.FlgUiUse == null)
            {
                return;
            }

            if (want)
            {
                uiInputKey = $"CradleLoader.CUI.{Handler.Name}.{RuntimeHelpers.GetHashCode(this)}";
                IN.FlgUiUse.Add(uiInputKey);
            }
            else
            {
                IN.FlgUiUse.Rem(uiInputKey);
                uiInputKey = null;
            }
        }

        /// <summary>Creates a runtime instance for <paramref name="handler"/> in state <see cref="CUIState.Unbuilt"/>; it is built on the first <see cref="Show"/>.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="handler"/> is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">This <paramref name="handler"/> already has a runtime instance.</exception>
        public CUIRuntime(ICUI handler)
        {
            Handler = handler ?? throw new ArgumentNullException(nameof(handler));
            handlerIndex.Add(handler, this);
            liveInstances.Add(new WeakReference<CUIRuntime>(this));
        }

        /// <summary>Looks up the runtime instance of an <see cref="ICUI"/>; null if none.</summary>
        public static CUIRuntime Of(ICUI handler)
        {
            if (handler == null)
            {
                return null;
            }

            return handlerIndex.TryGetValue(handler, out CUIRuntime runtime) ? runtime : null;
        }

        /// <summary>
        /// Shows; builds first if not built yet (GetUIWindow + BuildUI). If building throws, the partly built parts are torn down, the state stays unbuilt and the exception propagates.
        /// Building uses the game's materials and fonts, so the first show must come after game assets are loaded (<see cref="CLAPI.Game.Assets.IsReady"/>);
        /// the mod's OnDataLoaded is still too early; use <see cref="CLAPI.Game.Assets.WhenReady"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">Already destroyed, or game assets are not loaded yet when building.</exception>
        public void Show()
        {
            ThrowIfDestroyed(nameof(Show));
            if (State == CUIState.Shown)
            {
                return;
            }

            if (State == CUIState.Unbuilt)
            {
                if (!API.GameSessionRuntime.IsReady)
                {
                    throw new InvalidOperationException(
                        $"[CradleLoader.UI] CUI \"{Handler.Name}\" shown before the game finished loading its assets. " +
                        "Wrap the call in CLAPI.Game.Assets.WhenReady(...).");
                }

                Build();
            }

            family.activate();
            State = CUIState.Shown;
            FineUiInput();
            BringToFront();
        }

        /// <summary>Hides without destroying; can be shown again with <see cref="Show"/>. Does nothing if not shown.</summary>
        /// <exception cref="InvalidOperationException">Already destroyed.</exception>
        public void Hide()
        {
            ThrowIfDestroyed(nameof(Hide));
            if (State != CUIState.Shown)
            {
                return;
            }

            family.deactivate();
            State = CUIState.Hidden;
            FineUiInput();
        }

        /// <summary>
        /// Runs BuildUI again to refresh content from the view model's current state: a shown window refreshes in place (not reopened, no appear animation replayed),
        /// a hidden one is torn down and rebuilt on the next <see cref="Show"/>, an unbuilt one does nothing. If the in-place refresh throws, the window is torn down back to unbuilt and the exception propagates.
        /// </summary>
        /// <exception cref="InvalidOperationException">Already destroyed.</exception>
        public void Rebuild()
        {
            ThrowIfDestroyed(nameof(Rebuild));
            switch (State)
            {
                case CUIState.Shown:
                    try
                    {
                        CuiBinder.RebuildInPlace(Handler, window);
                    }
                    catch
                    {
                        Teardown();
                        State = CUIState.Unbuilt;
                        FineUiInput();
                        throw;
                    }

                    break;

                case CUIState.Hidden:
                    Teardown();
                    State = CUIState.Unbuilt;
                    break;
            }
        }

        /// <summary>Destroys; cannot be shown again. If registered by name the name is unregistered too, so the name (or the same <see cref="ICUI"/> instance) can be registered again.</summary>
        /// <exception cref="InvalidOperationException">Already destroyed.</exception>
        public void Destroy()
        {
            ThrowIfDestroyed(nameof(Destroy));
            // Released first: the teardown can throw when the game has already destroyed parts of the window.
            HoldsUiInput = false;
            if (State != CUIState.Unbuilt)
            {
                Teardown();
            }

            State = CUIState.Destroyed;
            FineUiInput();
            CUIManager.Unregister(this);

            // Remove from the index: the same ICUI instance can be registered again later (the constructor uses Add, which rejects duplicates), and Of no longer returns this destroyed runtime.
            handlerIndex.Remove(Handler);
            liveInstances.RemoveAll(entry => !entry.TryGetTarget(out CUIRuntime runtime) || runtime == this);
        }

        /// <summary>Gives this CUI the game's input focus; does nothing if not shown.</summary>
        public void Focus()
        {
            if (State != CUIState.Shown)
            {
                return;
            }

            window.Focusable();
            window.Focus();
            BringToFront();
        }

        /// <summary>Moves to the front of the shown CUIs and reassigns z slots to all hosts: the oldest at 0 (same as when only one is open), newer ones further forward; old windows beyond the slot count all share 0.</summary>
        private void BringToFront()
        {
            stacking.Remove(this);
            stacking.Add(this);
            stacking.RemoveAll(runtime => runtime.State != CUIState.Shown || runtime.host == null);
            int count = stacking.Count;
            for (int i = 0; i < count; i++)
            {
                int slot = Math.Max(0, i - Math.Max(0, count - StackSlots));
                Transform transform = stacking[i].host.transform;
                Vector3 position = transform.localPosition;
                position.z = -slot * StackStep;
                transform.localPosition = position;
            }
        }

        /// <summary>Whether it currently holds input focus; false when not built.</summary>
        public bool IsFocused => window != null && window.isFocused();

        private void ThrowIfDestroyed(string operation)
        {
            if (State == CUIState.Destroyed)
            {
                throw new InvalidOperationException($"CUI \"{Handler.Name}\" has been destroyed; cannot {operation}.");
            }
        }

        private void Build()
        {
            // The host must stay enabled: UiBoxDesignerFamily initializes in OnEnable, and disabling it early causes a NullReferenceException.
            host = new GameObject($"CUI.{Handler.Name}");
            if (CUIManager.Root != null)
            {
                host.transform.SetParent(CUIManager.Root.transform, false);
            }

            try
            {
                family = host.AddComponent<UiBoxDesignerFamily>();
                window = Handler.GetUIWindow(family);
                Handler.BuildUI(window);
            }
            catch
            {
                Teardown();
                throw;
            }
        }

        private void Teardown()
        {
            // Unsubscribe bindings first: Destroy takes effect only at the end of the frame, and view model notifications must not reach controls being torn down in between.
            CuiBinder.Release(window);

            if (family != null)
            {
                family.destruct();
            }

            if (host != null)
            {
                UnityEngine.Object.Destroy(host);
            }

            host = null;
            family = null;
            window = null;
        }

        /// <summary>Rebuilds every built instance after a language change; returns how many were rebuilt. A single failed rebuild is only logged.</summary>
        internal static int RefreshAllForLocaleChange()
        {
            int affected = 0;

            // Walk backwards, removing collected entries along the way.
            for (int i = liveInstances.Count - 1; i >= 0; i--)
            {
                if (!liveInstances[i].TryGetTarget(out CUIRuntime runtime))
                {
                    liveInstances.RemoveAt(i);
                    continue;
                }

                try
                {
                    if (runtime.RefreshForLocaleChange())
                    {
                        affected++;
                    }
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, $"rebuilding CUI \"{runtime.Handler.Name}\" after the language change");
                }
            }

            return affected;
        }

        /// <summary>Rebuilds a shown instance in place (same as <see cref="Rebuild"/>); a hidden one is only torn down and rebuilt on the next Show. A failed rebuild goes back to unbuilt.</summary>
        private bool RefreshForLocaleChange()
        {
            if (State != CUIState.Shown && State != CUIState.Hidden)
            {
                return false;
            }

            Rebuild();
            return true;
        }
    }
}
