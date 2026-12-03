using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using nel;
using CradleLoader.Localization;
using UnityEngine;
using XX;

namespace CradleLoader.Loader
{
    /// <summary>模组管理页右侧的详情浮窗，复刻原版设置页行为：只挂 fnHover 不挂 fnOut，鼠标移开后仍显示最后悬停项，避免闪烁。</summary>
    internal static class CLModDetailPopup
    {
        const string DesignerName = "CLModuleDetail";

        /// <summary>正文 <see cref="FillBlock"/> 的检索名：靠它复用已建好的文本块，只换字不重建。</summary>
        const string TextName = "__CL_DETAIL_P";

        const float PopupW = 360f;
        const float PopupH = 160f;
        const float GapX = 4f;      // 与主面板右边缘的间隙，同原版
        const float MarginLR = 20f; // use_w = PopupW - MarginLR * 2 = 320
        const float TextSize = 14f;

        /// <summary>Unity 单位与界面像素的换算：1 单位 = 64 像素。</summary>
        const float UnitPixels = 64f;

        // 出现动画：方向 2、位移 40，同原版 BxDesc。
        const int AppearDir = 2;
        const float AppearLen = 40f;

        // 行数多时收紧行距，避免固定高度里放不下；阈值与原版同思路，按我们更长的正文上调。
        const int DenseLineThreshold = 6;
        const float LineSpacingLoose = 1.15f;
        const float LineSpacingDense = 0.92f;

        // 超长字段截断长度。Description / Url 来自模组作者在 About.xml 里填的内容，没有任何长度约束。
        const int HeadlineMax = 40;
        const int FieldMax = 46;
        const int DescriptionMax = 120;

        static readonly Color32 TextColor = new Color32(56, 56, 56, 255);
        static readonly Color32 ErrorColor = new Color32(168, 42, 32, 255);

        static UiBoxDesigner designer;
        static UiBoxDesigner owner;

        /// <summary>当前正在展示的模组包（按引用）；没有展示时为 null。</summary>
        static ModPackage currentPackage;

        /// <summary>首次调用时建出浮窗并立即隐藏（否则打开管理页时浮窗会先亮着）；重复调用只更新 owner 引用。</summary>
        internal static void Ensure(UiBoxDesignerFamily family, UiBoxDesigner ownerBox)
        {
            owner = ownerBox;

            if (designer != null)
            {
                return;
            }

            // 后 Create 的 designer z 更小，会画在主面板上层。
            designer = family.Create(
                DesignerName, 0f, 0f, PopupW, PopupH,
                -1, 30f, UiBoxDesignerFamily.MASKTYPE.BOX);
            designer.use_scroll = false;
            designer.getBox().frametype = UiBox.FRAMETYPE.MAIN;

            family.setAutoActivate(designer, false);
            designer.Focusable(false); // 不参与焦点，否则会和主列表抢，导致键盘导航失效
            designer.deactivate();

        }

        /// <summary>收起浮窗并忘掉当前项；管理页关闭时必须调用，否则残留状态会让下次打开时误点亮浮窗。</summary>
        internal static void Reset()
        {
            currentPackage = null;
            designer?.deactivate();
        }

        /// <summary>悬停某个模组包行时调用：换内容并移到该行右侧；<paramref name="targetEnabled"/> 可能只是尚未落盘的缓存状态。</summary>
        internal static void Show(aBtn button, ModPackage package, bool targetEnabled, string error)
        {
            if (designer == null || owner == null)
            {
                return;
            }

            currentPackage = package;
            SetText(Compose(package, targetEnabled, error), error != null);
            MoveTo(button);
        }

        /// <summary>列表重建后调用：按 <see cref="currentPackage"/> 的引用重新查，只换文字不动位置（各行高度统一，重建后原地不动）；查不到则收起浮窗。</summary>
        internal static void Refresh(
            IReadOnlyList<ModPackage> packages,
            Func<ModPackage, bool> targetEnabled,
            IDictionary<ModPackage, string> errors)
        {
            if (designer == null || currentPackage == null)
            {
                return;
            }

            foreach (ModPackage package in packages)
            {
                if (!ReferenceEquals(package, currentPackage))
                {
                    continue;
                }

                errors.TryGetValue(package, out string error);
                SetText(Compose(package, targetEnabled(package), error), error != null);
                return;
            }

            Reset();
        }

        /// <summary>把浮窗摆到 <paramref name="button"/> 所在行的右外侧；y 坐标已扣掉滚动位移，故滚动后依然对齐。</summary>
        static void MoveTo(aBtn button)
        {
            UiBox ownerBox = owner.getBox();
            float x = owner.swidth / 2f + PopupW / 2f + GapX + ownerBox.get_deperture_x();
            float y = button.get_Skin().getLocalPosFromContainer().y * UnitPixels + ownerBox.get_deperture_y();

            if (designer.isActive())
            {
                designer.position(x, y); // 已经亮着，平滑滑到新行
            }
            else
            {
                designer.activate();
                designer.positionD(x, y, AppearDir, AppearLen); // 首次亮起，播出现动画
            }
        }

        /// <summary>写入正文；首次 Clear+addP 建块，之后只改文字与行距。</summary>
        static void SetText(string text, bool isError)
        {
            float lineSpacing = CountLines(text) >= DenseLineThreshold ? LineSpacingDense : LineSpacingLoose;
            Color32 color = isError ? ErrorColor : TextColor;

            if (designer.Get(TextName) is FillBlock block)
            {
                block.lineSpacing = lineSpacing;
                block.TxCol = color;
                block.text_content = text;
                return;
            }

            designer.Clear();
            designer.margin_in_lr = MarginLR;
            designer.margin_in_tb = 0f;
            designer.WH(PopupW, PopupH);
            designer.alignx = ALIGN.LEFT;

            // html 保持 false：第三方填的文本若含 '<' 会被富文本解析器吃掉。
            // text_auto_wrap 须显式设 true，默认值 TX.isEnglishLang() 在中文环境下为 false。
            designer.addP(new DsnDataP(text, false)
            {
                name = TextName,
                size = TextSize,
                alignx = ALIGN.LEFT,
                aligny = ALIGNY.MIDDLE,
                TxCol = color,
                swidth = designer.use_w,
                sheight = designer.use_h,
                text_auto_wrap = true,
                lineSpacing = lineSpacing,
            });
        }

        /// <summary>拼出浮窗正文，一条一行。</summary>
        static string Compose(ModPackage package, bool targetEnabled, string error)
        {
            var text = new StringBuilder();

            // 标题与列表行一致；文件名放在状态行之后，便于对上磁盘上的那个文件。
            text.Append(Clip(CLManagementUI.Headline(package), HeadlineMax));

            if (package.Author != null)
            {
                text.Append('\n')
                    .Append(CLAPI.Localization.Text(ModManagerStrings.DetailAuthor))
                    .Append(Clip(package.Author, FieldMax));
            }

            if (package.Description != null)
            {
                text.Append('\n')
                    .Append(CLAPI.Localization.Text(ModManagerStrings.DetailDescription))
                    .Append(Clip(package.Description, DescriptionMax));
            }

            if (package.Url != null)
            {
                text.Append('\n')
                    .Append(CLAPI.Localization.Text(ModManagerStrings.DetailUrl))
                    .Append(Clip(package.Url, FieldMax));
            }

            if (targetEnabled != package.Enabled)
            {
                // 已改动但未落盘：需说清现状与重启后的结果，避免玩家以为点一下就生效。
                text.Append('\n').Append(CLAPI.Localization.Text(package.Enabled
                    ? ModManagerStrings.DetailPendingDisable
                    : ModManagerStrings.DetailPendingEnable));
            }
            else if (!package.Enabled)
            {
                // 无待应用改动，磁盘现状就是本次启动状态，不必再提"重启后生效"。
                text.Append('\n').Append(CLAPI.Localization.Text(ModManagerStrings.DetailDisabled));
            }

            // 没加载上就说明原因（清单有误、缺依赖、不支持当前游戏版本、解包失败等）；禁用的包清单坏了也要显示，玩家启用前就能看到
            // （这种包状态是 Disabled，不算 HasProblem，所以直接看有没有原因）。原因是整句英文，按简介的长度截断。
            if (package.Problem != null)
            {
                text.Append('\n')
                    .Append(CLAPI.Localization.Text(ModManagerStrings.DetailProblem))
                    .Append(Clip(package.Problem, DescriptionMax));
            }

            text.Append('\n').Append(Path.GetFileName(package.SourcePath));

            if (error != null)
            {
                text.Append('\n')
                    .Append(CLAPI.Localization.Text(ModManagerStrings.DetailFailed))
                    .Append(Clip(error, FieldMax));
            }

            return text.ToString();
        }

        /// <summary>截断超长字段，避免第三方长文本把后面的行挤没。</summary>
        static string Clip(string text, int max)
        {
            return text == null || text.Length <= max ? text : text.Substring(0, max - 1) + "…";
        }

        static int CountLines(string text)
        {
            int lines = 1;

            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    lines++;
                }
            }

            return lines;
        }
    }
}
