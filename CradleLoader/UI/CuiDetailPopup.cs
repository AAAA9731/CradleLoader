using System.Collections.Generic;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>
    /// The description popup to the right of a window: when the mouse is over a button bound to Description, shows the description right of the window, aligned with that row;
    /// like the game's settings page description box (BxDesc), it only changes on hover and keeps the last item after moving away.
    /// One per window family (UiBoxDesignerFamily), created in that family on first use, so it shows, hides and is destroyed with the window.
    /// </summary>
    internal sealed class CuiDetailPopup : MonoBehaviour
    {
        const float PopupW = 360f;
        const float PopupH = 160f;
        const float GapX = 4f;
        const float MarginLR = 20f;
        const float TextSize = 14f;

        /// <summary>UI pixels to Unity units: 1 unit = 64 pixels.</summary>
        const float UnitPixels = 64f;

        // Appear animation: direction 2, offset 40, same as the game's BxDesc.
        const int AppearDir = 2;
        const float AppearLen = 40f;

        // With many lines, tighten line spacing to fit the fixed height.
        const int DenseLineThreshold = 6;
        const float LineSpacingLoose = 1.15f;
        const float LineSpacingDense = 0.92f;

        const string TextName = "__CUI_DETAIL_P";

        static readonly Color32 TextColor = new Color32(56, 56, 56, 255);

        UiBoxDesigner popup;
        UiBoxDesigner owner;
        FillBlock textBlock;

        /// <summary>Which button's description is shown; null when nothing is shown.</summary>
        internal aBtn Current { get; private set; }

        /// <summary>The popup already created in <paramref name="window"/>'s family; null if none yet (does not create one).</summary>
        internal static CuiDetailPopup Find(UiBoxDesigner window)
        {
            UiBoxDesignerFamily family = window == null ? null : window.GetComponentInParent<UiBoxDesignerFamily>();
            return family == null ? null : family.GetComponent<CuiDetailPopup>();
        }

        /// <summary>The popup of <paramref name="window"/>'s family, created if missing; null if the window is not in a family.</summary>
        internal static CuiDetailPopup For(UiBoxDesigner window)
        {
            UiBoxDesignerFamily family = window.GetComponentInParent<UiBoxDesignerFamily>();
            if (family == null)
            {
                return null;
            }

            CuiDetailPopup popup = family.GetComponent<CuiDetailPopup>();
            if (popup == null)
            {
                popup = family.gameObject.AddComponent<CuiDetailPopup>();
            }

            return popup;
        }

        /// <summary>Shows <paramref name="button"/>'s description, moving the popup right of its row. Hides on an empty description. A null <paramref name="color"/> uses the default text color.</summary>
        internal void Show(UiBoxDesigner window, aBtn button, string text, Color32? color = null)
        {
            if (string.IsNullOrEmpty(text))
            {
                Hide();
                return;
            }

            Ensure(window);
            owner = window;
            Current = button;
            SetText(text, color);

            UiBox ownerBox = owner.getBox();
            float x = owner.swidth / 2f + PopupW / 2f + GapX + ownerBox.get_deperture_x();
            float y = button.get_Skin().getLocalPosFromContainer().y * UnitPixels + ownerBox.get_deperture_y();
            if (popup.isActive())
            {
                popup.position(x, y);
            }
            else
            {
                popup.activate();
                popup.positionD(x, y, AppearDir, AppearLen);
            }
        }

        /// <summary>Changes only the text and color, not the position (for when the shown button's description changes).</summary>
        internal void Refresh(string text, Color32? color = null)
        {
            if (popup == null || Current == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(text))
            {
                Hide();
                return;
            }

            SetText(text, color);
        }

        internal void Hide()
        {
            Current = null;
            if (popup != null)
            {
                popup.deactivate();
            }
        }

        /// <summary>Called when a window is rebuilt or torn down: hides the popup if it shows this window's description, since the button is gone.</summary>
        internal void Forget(UiBoxDesigner window)
        {
            if (owner == window)
            {
                Hide();
                owner = null;
            }
        }

        void Ensure(UiBoxDesigner window)
        {
            if (popup != null)
            {
                return;
            }

            // Windows created later have a smaller z and draw in front.
            UiBoxDesignerFamily family = GetComponent<UiBoxDesignerFamily>();
            popup = family.Create("CUI.DetailPopup", 0f, 0f, PopupW, PopupH, -1, 30f, UiBoxDesignerFamily.MASKTYPE.BOX);
            popup.use_scroll = false;
            popup.getBox().frametype = UiBox.FRAMETYPE.MAIN;
            family.setAutoActivate(popup, false);
            popup.Focusable(false); // Does not take focus, otherwise the main window's arrow-key navigation stops working
            popup.deactivate();
        }

        void SetText(string text, Color32? color)
        {
            float lineSpacing = CountLines(text) >= DenseLineThreshold ? LineSpacingDense : LineSpacingLoose;
            if (textBlock != null)
            {
                // The FillBlock.TxCol setter changes the text color directly, so changing color, like changing text, needs no block rebuild.
                textBlock.TxCol = color ?? TextColor;
                textBlock.lineSpacing = lineSpacing;
                textBlock.Txt(text);
                return;
            }

            popup.Clear();
            popup.margin_in_lr = MarginLR;
            popup.margin_in_tb = 0f;
            popup.WH(PopupW, PopupH);
            popup.alignx = ALIGN.LEFT;

            // html off: a '<' in third-party text would be eaten by rich text; text_auto_wrap must be turned on explicitly because it defaults to false in the Chinese locale.
            textBlock = popup.addP(new DsnDataP(text, false)
            {
                name = TextName,
                size = TextSize,
                alignx = ALIGN.LEFT,
                aligny = ALIGNY.MIDDLE,
                TxCol = color ?? TextColor,
                swidth = popup.use_w,
                sheight = popup.use_h,
                text_auto_wrap = true,
                lineSpacing = lineSpacing,
            });
        }

        static int CountLines(string text)
        {
            int lines = 1;
            foreach (char c in text)
            {
                if (c == '\n')
                {
                    lines++;
                }
            }

            return lines;
        }
    }
}
