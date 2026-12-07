using System;
using CradleLoader.Infra;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>屏幕中央的确认框。</summary>
    public static class CuiDialog
    {
        const float DialogW = 480f;
        const float DialogH = 300f;
        const float TextH = 170f;
        const float ButtonW = 180f;
        const float ButtonH = 30f;
        const float TextSize = 15f;

        // 出现动画：方向 2（自下而上）、位移 40。
        const int AppearDir = 2;
        const float AppearLen = 40f;

        static readonly Color32 TextColor = new Color32(56, 56, 56, 255);

        // 开着的确认框个数，和最近一次确认框用掉取消键的帧：下面的窗口据此不再处理同一下取消键。
        static int openCount;
        static int cancelConsumedFrame = -1;

        /// <summary>
        /// 有确认框开着，或者这一帧的取消键刚被确认框用掉。转发取消键给下面窗口的地方（标题画面的窗口按钮、ESC 菜单的自定义分类）要先看它：
        /// 确认框是模态的，取消键只归它。
        /// </summary>
        internal static bool HoldsCancel => openCount > 0 || cancelConsumedFrame == Time.frameCount;

        /// <summary>有确认框开着。</summary>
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

        /// <summary>确认框用掉了这一帧的取消键：记下帧号，并清掉原版的按下状态，同一帧后面读 <c>IN.isCancel</c> / <c>IN.isCancelPD</c> 的都读不到。</summary>
        internal static void ConsumeCancel()
        {
            cancelConsumedFrame = Time.frameCount;
            IN.clearCancelPushDown(true);
        }

        /// <summary>
        /// 弹出确认框：一段说明加"确定""取消"两个按钮。点哪个按钮都先关掉确认框再回调。
        /// 确认框拿走输入焦点、选中"确定"；关掉时把焦点和选中的按钮还给打开前的窗口。
        /// 确认框盖在所有 CUI 窗口前面。取消键（Esc / X、手柄，跟随改键）归确认框，等同点"取消"，不会再传给下面的窗口；
        /// 但不拦下面窗口的点击：需要时调用方自己先收起或锁住下面的窗口。
        /// 要在游戏资源加载完之后调用（同 <see cref="CUIRuntime.Show"/>）。
        /// </summary>
        /// <param name="message">说明文字，可以换行；放不下 170 像素高的会被截掉。</param>
        /// <param name="onConfirm">点"确定"后调用，可为 null；抛的异常被记日志、不外传。</param>
        /// <param name="onCancel">点"取消"或按取消键后调用，可为 null；抛的异常被记日志、不外传。用 <see cref="CuiDialogHandle.Close"/> 关掉时不调用。</param>
        /// <param name="confirmText">确定按钮的文字，为 null 时用原版的"确定"（<c>&amp;&amp;Submit</c>）。</param>
        /// <param name="cancelText">取消按钮的文字，为 null 时用原版的"取消"（<c>&amp;&amp;Cancel</c>）。</param>
        /// <exception cref="InvalidOperationException">游戏资源还没加载完。</exception>
        public static CuiDialogHandle Confirm(string message, Action onConfirm, Action onCancel = null, string confirmText = null, string cancelText = null)
        {
            return Show(message, onConfirm, onCancel, confirmText, cancelText, withCancel: true, nameof(Confirm));
        }

        /// <summary>
        /// 弹出只有一个按钮的提示框（CradleLoader 自己用，比如模组管理页说明 zip 为什么装不了）。其余同 <see cref="Confirm"/>：点按钮先关掉再回调 <paramref name="onClose"/>。
        /// </summary>
        /// <param name="message">说明文字，规则同 <see cref="Confirm"/>。</param>
        /// <param name="onClose">点按钮或按取消键后调用，可为 null。</param>
        /// <param name="buttonText">按钮文字，为 null 时用原版的"确定"（<c>&amp;&amp;Submit</c>）。</param>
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

            // 要在确认框抢走之前记下来，关掉时还回去。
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

                // html 关掉：调用方拼进来的文件名等若带 '<' 会被富文本吃掉；text_auto_wrap 要显式打开。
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

                // 取消键：有"取消"按钮的等同点它，只有一个按钮的提示框等同点那个按钮。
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

    /// <summary><see cref="CuiDialog.Confirm"/> 弹出的确认框。</summary>
    public sealed class CuiDialogHandle
    {
        /// <summary>收起动画最多等这么多帧，到时还没放完也销毁。</summary>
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

        /// <summary>还显示着（没点按钮、没 <see cref="Close"/>）。</summary>
        public bool IsOpen => open && host != null;

        /// <summary>不回调，关掉（播收起动画，放完销毁），焦点和选中的按钮还给打开前的窗口。已经关了的什么都不做。</summary>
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
                // 放收起动画，过 CloseFramesMax 帧销毁。窗口族默认在动画放完时停用宿主（runIRD），
                // 停用过程中不能销毁（Unity 报 "Cannot destroy GameObject while it is being activated or deactivated"），所以关掉自动停用。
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
            // 焦点还在确认框上（或者已经没人拿着）才还回去：调用方在这之前给了别的窗口就不抢。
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

    /// <summary>确认框开着时每帧看取消键：按下就用掉这一下（下面的窗口读不到）并执行对应按钮的动作。</summary>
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
            // 文字输入中的取消键归输入框（同原版 IN.getKD 挡热键的规则）。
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

    /// <summary>挂在正在收起的确认框上：等满帧数（收起动画放完）销毁宿主。</summary>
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
