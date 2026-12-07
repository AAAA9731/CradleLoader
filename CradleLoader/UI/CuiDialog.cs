using System;
using CradleLoader.Infra;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>A confirmation dialog in the center of the screen.</summary>
    public static class CuiDialog
    {
        const float DialogW = 480f;
        const float DialogH = 300f;
        const float TextH = 170f;
        const float ButtonW = 180f;
        const float ButtonH = 30f;
        const float TextSize = 15f;

        // Appear animation: direction 2 (bottom to top), offset 40.
        const int AppearDir = 2;
        const float AppearLen = 40f;

        static readonly Color32 TextColor = new Color32(56, 56, 56, 255);

        // Number of open dialogs and the frame where a dialog last consumed the cancel key: windows below use them to skip that same cancel press.
        static int openCount;
        static int cancelConsumedFrame = -1;

        /// <summary>
        /// A dialog is open, or a dialog just consumed this frame's cancel key. Places that forward the cancel key to windows below (title screen window buttons, custom ESC menu categories) check this first:
        /// the dialog is modal and the cancel key belongs to it alone.
        /// </summary>
        internal static bool HoldsCancel => openCount > 0 || cancelConsumedFrame == Time.frameCount;

        /// <summary>A dialog is open.</summary>
        internal static bool AnyOpen => openCount > 0;

        internal static void Opened()
        {
            openCount++;
            EscMenu.GameMenuCategoryController.SyncCancelable();
        }

        internal static void Closed()
        {
            if (openCount > 0)
            {
                openCount--;
            }

            EscMenu.GameMenuCategoryController.SyncCancelable();
        }

        /// <summary>A dialog consumed this frame's cancel key: records the frame number and clears the game's pressed state, so later reads of <c>IN.isCancel</c> / <c>IN.isCancelPD</c> in the same frame see nothing.</summary>
        internal static void ConsumeCancel()
        {
            cancelConsumedFrame = Time.frameCount;
            IN.clearCancelPushDown(true);
        }

        /// <summary>
        /// Shows a confirmation dialog: a message plus "OK" and "Cancel" buttons. Either button closes the dialog first, then calls back.
        /// The dialog takes input focus and selects "OK"; on close, focus and the selected button return to the window that had them before.
        /// The dialog sits in front of all CUI windows. The cancel key (Esc / X, gamepad, following key bindings) belongs to the dialog, acts as "Cancel" and is not passed to windows below;
        /// clicks on windows below are not blocked, though: callers hide or lock those windows first if needed.
        /// Call after game assets are loaded (same as <see cref="CUIRuntime.Show"/>).
        /// </summary>
        /// <param name="message">Message text; may contain line breaks. Anything beyond 170 pixels of height is cut off.</param>
        /// <param name="onConfirm">Called after "OK"; may be null. Exceptions it throws are logged, not propagated.</param>
        /// <param name="onCancel">Called after "Cancel" or the cancel key; may be null. Exceptions it throws are logged, not propagated. Not called when closed with <see cref="CuiDialogHandle.Close"/>.</param>
        /// <param name="confirmText">Text of the OK button; null uses the game's "OK" (<c>&amp;&amp;Submit</c>).</param>
        /// <param name="cancelText">Text of the Cancel button; null uses the game's "Cancel" (<c>&amp;&amp;Cancel</c>).</param>
        /// <exception cref="InvalidOperationException">Game assets are not loaded yet.</exception>
        public static CuiDialogHandle Confirm(string message, Action onConfirm, Action onCancel = null, string confirmText = null, string cancelText = null)
        {
            return Show(message, onConfirm, onCancel, confirmText, cancelText, withCancel: true, nameof(Confirm));
        }

        /// <summary>
        /// Shows a notice with a single button (used by CradleLoader itself, for example when the mod manager explains why a zip cannot be installed). Otherwise like <see cref="Confirm"/>: the button closes the notice first, then calls <paramref name="onClose"/>.
        /// </summary>
        /// <param name="message">Message text; same rules as <see cref="Confirm"/>.</param>
        /// <param name="onClose">Called after the button or the cancel key; may be null.</param>
        /// <param name="buttonText">Button text; null uses the game's "OK" (<c>&amp;&amp;Submit</c>).</param>
        internal static CuiDialogHandle Notice(string message, Action onClose = null, string buttonText = null)
        {
            return Show(message, onClose, null, buttonText, null, withCancel: false, nameof(Notice));
        }

        static CuiDialogHandle Show(string message, Action onConfirm, Action onCancel, string confirmText, string cancelText, bool withCancel, string caller)
        {
            if (!API.GameSessionRuntime.IsReady)
            {
                throw new InvalidOperationException(
                    $"[CradleLoader.UI] CuiDialog.{caller} called before the game finished loading its assets. " +
                    "Wrap the call in CLAPI.Game.Assets.WhenReady(...).");
            }

            // Record it before the dialog takes focus, and give it back on close.
            UiBox previousFocus = UiBox.CurFocus;
            aBtn previousSelection = aBtn.PreSelected;

            var host = new GameObject("CUI.Dialog");
            if (CUIManager.Root != null)
            {
                host.transform.SetParent(CUIManager.Root.transform, false);
            }

            Vector3 position = host.transform.localPosition;
            position.z = -UiDepth.CuiDialogLift;
            host.transform.localPosition = position;

            var handle = new CuiDialogHandle(host, previousFocus, previousSelection);
            try
            {
                Action confirmAction = () =>
                {
                    handle.Close();
                    CLAPI.Errors.Guard(() => onConfirm?.Invoke(), "running a CUI dialog's confirm action");
                };
                Action cancelAction = () =>
                {
                    handle.Close();
                    CLAPI.Errors.Guard(() => onCancel?.Invoke(), "running a CUI dialog's cancel action");
                };

                UiBoxDesignerFamily family = host.AddComponent<UiBoxDesignerFamily>();
                UiBoxDesigner designer = family.Create("CUI.Dialog", 0f, 0f, DialogW, DialogH, -1, 30f, UiBoxDesignerFamily.MASKTYPE.BOX);
                handle.Window = designer;
                designer.use_scroll = false;
                designer.getBox().frametype = UiBox.FRAMETYPE.MAIN;
                designer.alignx = ALIGN.CENTER;

                // html off: a '<' in caller-supplied text such as file names would be eaten by rich text; text_auto_wrap must be turned on explicitly.
                designer.addP(new DsnDataP(message ?? "", false)
                {
                    size = TextSize,
                    alignx = ALIGN.LEFT,
                    aligny = ALIGNY.MIDDLE,
                    TxCol = TextColor,
                    swidth = designer.use_w,
                    sheight = TextH,
                    text_auto_wrap = true,
                    lineSpacing = 1.15f,
                });
                designer.Br();

                aBtn confirm = designer.addButtonT<aBtnNel>(new DsnDataButton
                {
                    name = "dialog_confirm",
                    title = CLAPI.Localization.Text(confirmText ?? "&&Submit"),
                    w = ButtonW,
                    h = ButtonH,
                    fnClick = _ =>
                    {
                        confirmAction();
                        return true;
                    },
                });

                if (withCancel)
                {
                    designer.addButtonT<aBtnNel>(new DsnDataButton
                    {
                        name = "dialog_cancel",
                        title = CLAPI.Localization.Text(cancelText ?? "&&Cancel"),
                        w = ButtonW,
                        h = ButtonH,
                        fnClick = _ =>
                        {
                            cancelAction();
                            return true;
                        },
                    });
                }
                designer.Br();

                family.activate();
                designer.positionD(0f, 0f, AppearDir, AppearLen);
                designer.Focusable();
                designer.Focus();
                confirm.Select();

                // Cancel key: acts as the "Cancel" button when there is one, or as the only button of a notice.
                host.AddComponent<CuiDialogCancelKey>().Arm(handle, withCancel ? cancelAction : confirmAction);
            }
            catch
            {
                handle.Close();
                throw;
            }

            return handle;
        }
    }

    /// <summary>A dialog shown by <see cref="CuiDialog.Confirm"/>.</summary>
    public sealed class CuiDialogHandle
    {
        /// <summary>Maximum frames to wait for the close animation; destroyed then even if it has not finished.</summary>
        const int CloseFramesMax = 90;

        readonly GameObject host;
        readonly UiBox previousFocus;
        readonly aBtn previousSelection;
        bool open = true;

        internal CuiDialogHandle(GameObject host, UiBox previousFocus, aBtn previousSelection)
        {
            this.host = host;
            this.previousFocus = previousFocus;
            this.previousSelection = previousSelection;
            CuiDialog.Opened();
        }

        internal UiBoxDesigner Window { get; set; }

        /// <summary>Still shown (no button clicked, not <see cref="Close"/>d).</summary>
        public bool IsOpen => open && host != null;

        /// <summary>Closes without calling back (plays the close animation, destroyed afterwards); focus and the selected button return to the window that had them before. Does nothing if already closed.</summary>
        public void Close()
        {
            if (!open)
            {
                return;
            }

            open = false;
            CuiDialog.Closed();
            if (host == null)
            {
                return;
            }

            UiBox box = Window != null ? Window.getBox() : null;
            UiBoxDesignerFamily family = host.GetComponent<UiBoxDesignerFamily>();
            if (family != null && host.activeInHierarchy)
            {
                // Play the close animation and destroy after CloseFramesMax frames. The window family by default deactivates the host when the animation ends (runIRD),
                // and it cannot be destroyed while being deactivated (Unity reports "Cannot destroy GameObject while it is being activated or deactivated"), so auto-deactivation is turned off.
                family.auto_deactive_gameobject = false;
                host.AddComponent<CuiDialogReaper>().Arm(CloseFramesMax);
                family.deactivate();
            }
            else
            {
                UnityEngine.Object.Destroy(host);
            }

            Restore(box);
        }

        void Restore(UiBox box)
        {
            // Give focus back only if it is still on the dialog (or nobody holds it): if the caller gave it to another window in the meantime, do not take it.
            if (previousFocus != null && previousFocus != box && (UiBox.CurFocus == null || UiBox.CurFocus == box))
            {
                if (box != null && UiBox.CurFocus == box)
                {
                    UiBox.BlurFrom(box);
                }

                UiBox.FocusTo(previousFocus);
            }

            aBtn selected = aBtn.PreSelected;
            bool selectionInDialog = selected != null && Window != null && Window.isContainElement(selected);
            if (previousSelection != null && !previousSelection.destructed && (selected == null || selectionInDialog))
            {
                previousSelection.Select(move_scrollbox: false);
            }
        }
    }

    /// <summary>Watches the cancel key every frame while the dialog is open: a press is consumed (windows below do not see it) and runs the matching button's action.</summary>
    internal sealed class CuiDialogCancelKey : MonoBehaviour
    {
        CuiDialogHandle handle;
        Action action;

        internal void Arm(CuiDialogHandle owner, Action onCancelKey)
        {
            handle = owner;
            action = onCancelKey;
        }

        void Update()
        {
            // The cancel key during text input belongs to the input field (same rule as the game's IN.getKD blocking hotkeys).
            if (action == null || handle == null || !handle.IsOpen || InputFocus.IsTyping || !IN.isCancelPD())
            {
                return;
            }

            Action run = action;
            action = null;
            CuiDialog.ConsumeCancel();
            SND.Ui.play("cancel");
            run();
        }
    }

    /// <summary>Attached to a closing dialog: destroys the host once enough frames have passed (the close animation finished).</summary>
    internal sealed class CuiDialogReaper : MonoBehaviour
    {
        int framesLeft = -1;

        internal void Arm(int maxFrames) => framesLeft = maxFrames;

        void Update()
        {
            if (framesLeft >= 0 && --framesLeft < 0)
            {
                Destroy(gameObject);
            }
        }
    }
}
