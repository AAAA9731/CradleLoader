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

        /// <summary>
        /// 弹出确认框：一段说明加"确定""取消"两个按钮。点哪个按钮都先关掉确认框再回调。
        /// 确认框拿走输入焦点、选中"确定"；关掉时把焦点和选中的按钮还给打开前的窗口。
        /// 确认框盖在所有 CUI 窗口前面，但不拦下面窗口的点击：需要时调用方自己先收起或锁住下面的窗口。
        /// 要在游戏资源加载完之后调用（同 <see cref="CUIRuntime.Show"/>）。
        /// </summary>
        /// <param name="message">说明文字，可以换行；放不下 170 像素高的会被截掉。</param>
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
                        handle.Close();
                        CLAPI.Errors.Guard(() => onConfirm?.Invoke(), "running a CUI dialog's confirm action");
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
                            handle.Close();
                            CLAPI.Errors.Guard(() => onCancel?.Invoke(), "running a CUI dialog's cancel action");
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
