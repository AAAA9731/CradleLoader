using System;
using System.Collections.Generic;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.Settings.UI
{
    /// <summary>
    /// 把已注册的设置项画进原版设置界面（<c>nel.UiCFG</c>）并负责右侧说明框。设置项只出现在模组设置页（<see cref="ModSettingsPage"/>），
    /// 每个模组一块面板，这里负责往面板里画分区标题和设置行。
    /// </summary>
    internal static class CLSettingsScreen
    {
        /// <summary>说明框正文的检索名；与原版 <c>__CFG_DESC_P</c> 区分开，因原版块 <c>html = true</c> 会吃掉说明里的 '&lt;'。</summary>
        const string DescBlockName = "__PLRS_CFG_DESC_P";

        /// <summary>说明框尺寸，与原版 <c>UiCFG.desc_w/desc_h</c> 一致。</summary>
        const float DescW = 380f;
        const float DescH = 120f;
        const float DescMarginLR = 40f;
        const float DescTextSize = 16f;

        /// <summary>说明文字缩到放得下为止的下限（12，再小不好认）与每次缩的幅度。</summary>
        const float DescMinTextSize = 12f;
        const float DescSizeStep = 1f;

        /// <summary>行数多到这个程度就收紧行距，抄的原版阈值。</summary>
        const int DenseLineThreshold = 6;
        const float LineSpacingDense = 0.94f;
        const float LineSpacingLoose = 1.16f;

        /// <summary>原版文字色；<c>UiCFG.P</c> 的标签和 <c>fnShowDesc</c> 的说明框用的是同一个值。</summary>
        const uint TextColor = 4283780170u;

        /// <summary>分区分隔线的样式，取值同原版 <c>UiBoxDesigner.Hr(0.94f, 16f, 8f)</c>。</summary>
        const float HrWidthRatio = 0.94f;
        const float HrMargin = 16f;
        const uint HrColor = 2857717320u;

        /// <summary>Unity 单位与界面像素的换算：1 单位 = 64 像素。</summary>
        const float PixelsPerUnit = 64f;

        /// <summary>当前这个 UiCFG 实例上都画了哪些设置项，供 <see cref="Sync"/> 回拨界面。</summary>
        static readonly List<SettingDefinition> rendered = [];

        /// <summary>
        /// CradleLoader 这套设置界面状态（渲染记录、搜索登记、模组设置页、页签）当前属于哪个 <c>UiCFG</c>。
        /// 原版有三处建设置界面：标题画面、ESC 菜单、FATAL 场景；状态只有一份，跟着最近新建的那个走。
        /// 标题画面与 FATAL 场景每次打开都新建、关掉就拆，ESC 菜单的实例会被复用，见 <c>Patch_UiGMCCfg_initAppearMain</c>。
        /// </summary>
        internal static UiCFG Owner { get; private set; }

        /// <summary>新的设置界面开始构造：状态改归它，清空上一个界面的渲染记录与搜索登记表。由 <c>UiCFG</c> 构造函数的前置补丁调用。</summary>
        internal static void BeginScreen(UiCFG cfg)
        {
            Owner = cfg;
            rendered.Clear();
            SettingsSearchFilter.Clear();
        }

        /// <summary>界面被拆掉：是当前状态的主人就清掉主人并返回 true，由调用方一并清理；不是就什么都不动。</summary>
        internal static bool EndScreen(UiCFG cfg)
        {
            if (cfg == null || !ReferenceEquals(Owner, cfg))
            {
                return false;
            }

            Owner = null;
            rendered.Clear();
            return true;
        }

        /// <summary>
        /// 在 <c>BxOut</c> 当前挂载目标（一个模组的面板）尾部画出 <paramref name="groups"/>，分区与行登记进 <paramref name="tab"/> 供搜索。
        /// 返回画出的设置项条数。
        /// </summary>
        internal static int Append(UiCFG cfg, SettingsSearchFilter.TabRecorder tab, IEnumerable<SettingGroup> groups)
        {
            UiBoxDesigner box = cfg.BxOut;
            int settingCount = 0;
            bool first = true;

            foreach (SettingGroup group in groups)
            {
                try
                {
                    SettingsSearchFilter.GroupRecorder recorder = tab.OpenGroup(group);
                    GroupHeader(box, group, recorder, divider: !first);
                    first = false;
                    foreach (SettingDefinition setting in group.Settings)
                    {
                        SettingsRowRenderer.Render(cfg, box, setting, recorder.OpenRow(setting));
                        rendered.Add(setting);
                        settingCount++;
                    }
                }
                catch (Exception e)
                {
                    // 一个模组画崩不能连累整个设置界面。
                    CLAPI.Errors.Report(e, $"rendering the settings of {group.ModId} (the group is skipped)");
                }
            }

            return settingCount;
        }

        /// <summary>分区标题：一条分隔线（面板第一个分区不画）+ 一行居中文字；文字登记进搜索，分区里没有命中时划去。</summary>
        static void GroupHeader(UiBoxDesigner box, SettingGroup group, SettingsSearchFilter.GroupRecorder recorder, bool divider)
        {
            box.Br();
            if (divider)
            {
                box.addHr(new DsnDataHr
                {
                    draw_width_rate = HrWidthRatio,
                    swidth = box.use_w,
                    Col = C32.d2c(HrColor),
                    margin_t = HrMargin,
                    margin_b = HrMargin,
                    line_height = 1f,
                });
                box.Br();
            }

            recorder.Title = SettingsSearchFilter.Strike(Caption(box, group.DisplayTitle, "P_PLRS_GROUP_" + group.ModId, box.use_w));
            box.Br();
        }

        /// <summary>
        /// 一行文字，样式同原版 <c>UiCFG.P()</c>，但不调用它：<c>UiCFG.P()</c> 把参数当本地化键走 <c>TX.Get</c>，查不到时返回空串，模组的字面量会画成空白。这里收的是已求值的文案。
        /// </summary>
        /// <param name="box">画在这个原版面板里，先换行再画。</param>
        /// <param name="text">已求值的文案，原样显示。</param>
        /// <param name="name">文字块的控件名。</param>
        /// <param name="width">文字块宽度：标签用固定的标签栏宽度，分区标题铺满整行</param>
        /// <returns>画出来的文字块，供 <see cref="SettingsSearchFilter"/> 登记，不匹配时划去。</returns>
        internal static FillBlock Caption(UiBoxDesigner box, string text, string name, float width)
        {
            return box.Br().addP(new DsnDataP
            {
                text = text,
                name = name,
                size = 18f * (X.ENG_MODE ? 0.7f : 1f),
                alignx = ALIGN.CENTER,
                Col = MTRX.ColTrnsp,
                TxCol = C32.d2c(TextColor),
                swidth = width,
                sheight = 0f,
                text_auto_condense = true,
                text_auto_wrap = false,
                // 恒 false：文案是第三方填的，富文本解析器会吃掉里面的 '<'。
                html = false,
            });
        }

        /// <summary>把设置项当前值推回控件；<c>UiCFG</c> 实例复用，须靠此拨正两次打开之间值可能变化的界面。</summary>
        internal static void Sync(UiCFG cfg)
        {
            foreach (SettingDefinition setting in rendered)
            {
                try
                {
                    SettingsRowRenderer.Sync(cfg, setting);
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning($"[CradleLoader.Settings] Failed to sync the control display of {setting.RowKey}: {e}");
                }
            }
        }

        /// <summary>右侧说明框，复刻原版 <c>UiCFG.fnShowDesc</c>：无说明则收起，有则挪到当前行；鼠标移开后保留最后悬停的一条。</summary>
        internal static bool ShowDescription(UiCFG cfg, aBtn button, string desc)
        {
            UiBoxDesigner bxDesc = cfg.BxDesc;
            if (bxDesc == null)
            {
                return true;
            }

            // 0.30 起窄屏（致命错误画面里的设置）原版把说明框固定在底部，不跟行移动，见原版 fnShowDesc。
#if AIC_030_OR_GREATER
            bool fixedPosition = cfg.desc_bottom;
#else
            const bool fixedPosition = false;
#endif

            if (string.IsNullOrEmpty(desc))
            {
                if (!fixedPosition)
                {
                    bxDesc.positionD(bxDesc.getBox().get_deperture_x(), bxDesc.getBox().get_deperture_y(), 2, 40f);
                }

                bxDesc.deactivate();
                return true;
            }

            float lineSpacing = TX.countLine(desc) >= DenseLineThreshold ? LineSpacingDense : LineSpacingLoose;

            FillBlock block = bxDesc.Get(DescBlockName) as FillBlock;
            if (block != null)
            {
                block.lineSpacing = lineSpacing;
                block.text_content = desc;
            }
            else
            {
                bxDesc.Clear();
                bxDesc.margin_in_lr = DescMarginLR;
                bxDesc.margin_in_tb = 0f;
                bxDesc.WH(DescW, DescH);
                bxDesc.alignx = ALIGN.LEFT;
                bxDesc.addP(new DsnDataP(desc, false)
                {
                    name = DescBlockName,
                    size = DescTextSize,
                    alignx = ALIGN.CENTER,
                    aligny = ALIGNY.MIDDLE,
                    Col = MTRX.ColTrnsp,
                    TxCol = C32.d2c(TextColor),
                    swidth = bxDesc.use_w,
                    sheight = bxDesc.use_h,
                    // 默认值中文环境下为 false，须显式打开。
                    text_auto_wrap = true,
                    lineSpacing = lineSpacing,
                });

                block = bxDesc.Get(DescBlockName) as FillBlock;
            }

            FitText(bxDesc, block);

            // x 贴主面板右外侧，y 跟随当前悬停行，与原版算法一致。
            UiBoxDesigner box = cfg.BxOut;
            Vector3 local = button.get_Skin().getLocalPosFromContainer();
            float x = box.swidth / 2f + 190f + 4f + box.getBox().get_deperture_x();
            float y = local.y * PixelsPerUnit + box.getBox().get_deperture_y();

            if (bxDesc.isActive())
            {
                if (!fixedPosition)
                {
                    bxDesc.position(x, y);
                }
            }
            else
            {
                bxDesc.activate();
                if (!fixedPosition)
                {
                    bxDesc.positionD(x, y, 2, 40f);
                }
            }

            return true;
        }

        /// <summary>
        /// 把说明文字缩到框里放得下。模组的说明可能很长，游戏不裁剪也不缩放，会溢出；这里只缩字号、不改框，每次从原版字号重新开始缩。
        /// </summary>
        static void FitText(UiBoxDesigner bxDesc, FillBlock block)
        {
            if (block == null)
            {
                return;
            }

            float available = bxDesc.use_h;
            if (available <= 0f)
            {
                return;
            }

            float size = DescTextSize;
            block.size = size;

            // 缩小字号使高度单调下降，循环必收敛，最多四步。
            while (size > DescMinTextSize && TextMetrics.TextHeightOf(block) > available)
            {
                size = Math.Max(DescMinTextSize, size - DescSizeStep);
                block.size = size;
            }
        }
    }
}
