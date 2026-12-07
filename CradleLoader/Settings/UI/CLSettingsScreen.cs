using System;
using System.Collections.Generic;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.Settings.UI
{
    /// <summary>
    /// Draws registered settings into the game's settings screen (<c>nel.UiCFG</c>) and handles the description box on the right. Settings appear only on the mod settings page (<see cref="ModSettingsPage"/>),
    /// one panel per mod; this class draws section titles and setting rows into the panel.
    /// </summary>
    internal static class CLSettingsScreen
    {
        /// <summary>Lookup name of the description box body; kept separate from the game's <c>__CFG_DESC_P</c> because the game's block has <c>html = true</c>, which would eat '&lt;' in descriptions.</summary>
        const string DescBlockName = "__PLRS_CFG_DESC_P";

        /// <summary>Description box size, same as the game's <c>UiCFG.desc_w/desc_h</c>.</summary>
        const float DescW = 380f;
        const float DescH = 120f;
        const float DescMarginLR = 40f;
        const float DescTextSize = 16f;

        /// <summary>Lower limit when shrinking description text to fit (12; smaller is hard to read) and the step of each shrink.</summary>
        const float DescMinTextSize = 12f;
        const float DescSizeStep = 1f;

        /// <summary>Line spacing tightens at this many lines; threshold copied from the game.</summary>
        const int DenseLineThreshold = 6;
        const float LineSpacingDense = 0.94f;
        const float LineSpacingLoose = 1.16f;

        /// <summary>The game's text color; <c>UiCFG.P</c> labels and the <c>fnShowDesc</c> description box use the same value.</summary>
        const uint TextColor = 4283780170u;

        /// <summary>Section divider style, same values as the game's <c>UiBoxDesigner.Hr(0.94f, 16f, 8f)</c>.</summary>
        const float HrWidthRatio = 0.94f;
        const float HrMargin = 16f;
        const uint HrColor = 2857717320u;

        /// <summary>Unity units to UI pixels: 1 unit = 64 pixels.</summary>
        const float PixelsPerUnit = 64f;

        /// <summary>Which settings are drawn on the current UiCFG instance, so <see cref="Sync"/> can push values back to the screen.</summary>
        static readonly List<SettingDefinition> rendered = [];

        /// <summary>
        /// Which <c>UiCFG</c> currently owns CradleLoader's settings screen state (render records, search records, mod settings page, tabs).
        /// The game builds a settings screen in three places: the title screen, the ESC menu and the FATAL scene; there is only one state, which follows the most recently created one.
        /// The title screen and FATAL scene create a new one on every open and tear it down on close; the ESC menu instance is reused, see <c>Patch_UiGMCCfg_initAppearMain</c>.
        /// </summary>
        internal static UiCFG Owner { get; private set; }

        /// <summary>A new settings screen starts construction: state now belongs to it, and the previous screen's render records and search records are cleared. Called by the prefix on the <c>UiCFG</c> constructor.</summary>
        internal static void BeginScreen(UiCFG cfg)
        {
            Owner = cfg;
            rendered.Clear();
            SettingsSearchFilter.Clear();
        }

        /// <summary>The screen is torn down: if it owns the current state, clears the owner and returns true so the caller cleans up too; otherwise does nothing.</summary>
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
        /// Draws <paramref name="groups"/> at the end of <c>BxOut</c>'s current attach target (a mod's panel), recording sections and rows in <paramref name="tab"/> for search.
        /// Returns the number of settings drawn.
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
                    // One mod failing to draw must not break the whole settings screen.
                    CLAPI.Errors.Report(e, $"rendering the settings of {group.ModId} (the group is skipped)");
                }
            }

            return settingCount;
        }

        /// <summary>Section title: a divider (not for the panel's first section) plus a centered line of text; the text is recorded for search and struck through when nothing in the section matches.</summary>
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
        /// A line of text styled like the game's <c>UiCFG.P()</c> without calling it: <c>UiCFG.P()</c> treats its argument as a localization key through <c>TX.Get</c> and returns an empty string when not found, so a mod's literal text would draw blank. This takes already evaluated text.
        /// </summary>
        /// <param name="box">The game panel to draw in; breaks the line first.</param>
        /// <param name="text">Already evaluated text, shown as is.</param>
        /// <param name="name">Control name of the text block.</param>
        /// <param name="width">Width of the text block: labels use the fixed label column width, section titles span the whole row</param>
        /// <returns>The drawn text block, for <see cref="SettingsSearchFilter"/> to record and strike through when it does not match.</returns>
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
                // Always false: the text comes from third parties, and the rich text parser would eat '<' in it.
                html = false,
            });
        }

        /// <summary>Pushes settings' current values back to the controls; the <c>UiCFG</c> instance is reused, so this corrects the screen for values that may have changed between two opens.</summary>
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

        /// <summary>The description box on the right, replicating the game's <c>UiCFG.fnShowDesc</c>: hidden with no description, otherwise moved to the current row; keeps the last hovered entry after the mouse leaves.</summary>
        internal static bool ShowDescription(UiCFG cfg, aBtn button, string desc)
        {
            UiBoxDesigner bxDesc = cfg.BxDesc;
            if (bxDesc == null)
            {
                return true;
            }

            // From 0.30, on narrow screens (settings in the fatal error screen) the game pins the description box to the bottom instead of following the row; see the game's fnShowDesc.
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
                    // Defaults to false in the Chinese locale; must be turned on explicitly.
                    text_auto_wrap = true,
                    lineSpacing = lineSpacing,
                });

                block = bxDesc.Get(DescBlockName) as FillBlock;
            }

            FitText(bxDesc, block);

            // x hugs the outer right side of the main panel and y follows the hovered row, same as the game's algorithm.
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
        /// Shrinks the description text to fit the box. A mod's description may be long, and the game neither clips nor scales, so it would overflow; this only shrinks the font size, never the box, starting from the game's font size each time.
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

            // Shrinking the font size lowers the height monotonically, so the loop converges in at most four steps.
            while (size > DescMinTextSize && TextMetrics.TextHeightOf(block) > available)
            {
                size = Math.Max(DescMinTextSize, size - DescSizeStep);
                block.size = size;
            }
        }
    }
}
