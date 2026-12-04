using System.Collections.Generic;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>
    /// 窗口右侧的说明浮窗：鼠标移到绑了 Description 的按钮上时，在窗口右边、和这一行对齐的位置显示说明，
    /// 和原版设置页的说明框（BxDesc）一样只在悬停时换内容，移开后仍显示最后一项。
    /// 每个窗口族（UiBoxDesignerFamily）一个，第一次用到时在同一族里建出来，所以跟着窗口一起显示、隐藏、销毁。
    /// </summary>
    internal sealed class CuiDetailPopup : MonoBehaviour
    {
        const float PopupW = 360f;
        const float PopupH = 160f;
        const float GapX = 4f;
        const float MarginLR = 20f;
        const float TextSize = 14f;

        /// <summary>界面像素和 Unity 单位的换算：1 单位 = 64 像素。</summary>
        const float UnitPixels = 64f;

        // 出现动画：方向 2、位移 40，同原版 BxDesc。
        const int AppearDir = 2;
        const float AppearLen = 40f;

        // 行数多时收紧行距，固定高度里放得下。
        const int DenseLineThreshold = 6;
        const float LineSpacingLoose = 1.15f;
        const float LineSpacingDense = 0.92f;

        const string TextName = "__CUI_DETAIL_P";

        static readonly Color32 TextColor = new Color32(56, 56, 56, 255);

        UiBoxDesigner popup;
        UiBoxDesigner owner;
        FillBlock textBlock;

        /// <summary>正在显示的是哪个按钮的说明；没显示时为 null。</summary>
        internal aBtn Current { get; private set; }

        /// <summary><paramref name="window"/> 所在窗口族已经建出来的浮窗；还没有时为 null，不新建。</summary>
        internal static CuiDetailPopup Find(UiBoxDesigner window)
        {
            UiBoxDesignerFamily family = window == null ? null : window.GetComponentInParent<UiBoxDesignerFamily>();
            return family == null ? null : family.GetComponent<CuiDetailPopup>();
        }

        /// <summary><paramref name="window"/> 所在窗口族的浮窗，没有就建；窗口不在窗口族里时为 null。</summary>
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

        /// <summary>显示 <paramref name="button"/> 的说明，浮窗移到它那一行的右边。说明为空时收起。<paramref name="color"/> 为 null 时用默认文字色。</summary>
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

        /// <summary>只换文字和颜色，不动位置（显示中的那个按钮的说明变了时用）。</summary>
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

        /// <summary>窗口重建或拆掉时调用：浮窗显示的是这个窗口的说明就收起来，按钮已经不在了。</summary>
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

            // 后建的窗口 z 更小，画在前面。
            UiBoxDesignerFamily family = GetComponent<UiBoxDesignerFamily>();
            popup = family.Create("CUI.DetailPopup", 0f, 0f, PopupW, PopupH, -1, 30f, UiBoxDesignerFamily.MASKTYPE.BOX);
            popup.use_scroll = false;
            popup.getBox().frametype = UiBox.FRAMETYPE.MAIN;
            family.setAutoActivate(popup, false);
            popup.Focusable(false); // 不抢焦点，否则主窗口的方向键导航会失效
            popup.deactivate();
        }

        void SetText(string text, Color32? color)
        {
            float lineSpacing = CountLines(text) >= DenseLineThreshold ? LineSpacingDense : LineSpacingLoose;
            if (textBlock != null)
            {
                // FillBlock.TxCol 的 setter 直接改文字颜色，所以换色和换字一样不用重建块。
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

            // html 关掉：第三方文字里的 '<' 会被富文本吃掉；text_auto_wrap 要显式打开，中文环境下默认是 false。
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
