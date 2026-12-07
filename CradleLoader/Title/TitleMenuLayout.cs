using System;
using nel.title;
using UnityEngine;
using XX;

namespace CradleLoader.Title
{
    /// <summary>
    /// Layout of the title screen's top button row: vanilla hardcodes 4 buttons filling one row; the transpiler in <see cref="Patch.Patch_SceneTitleTemp_initButtons"/> calls here
    /// to compute columns, rows and container position from the actual button count, wrapping beyond <see cref="MaxButtonsPerRow"/>.
    /// </summary>
    internal static class TitleMenuLayout
    {
        // Vanilla hardcodes 4 top buttons in one row; the transpiler reads the column count computed here instead and wraps when over the limit.

        /// <summary>Maximum number of top buttons per row; more wrap to the next row.</summary>
        internal const int MaxButtonsPerRow = 6;

        // Vanilla container height 54px = button height 30px + 12px margin above and below; no extra row spacing, each extra row adds one button height.
        const float TopRowHeightBase = 54f;
        const float TopRowHeightStep = 30f;

        /// <summary>Columns actually used for a button count: at most <see cref="MaxButtonsPerRow"/> and at most the count itself.</summary>
        internal static int ButtonColumns(int totalCount)
        {
            return Math.Min(Math.Max(totalCount, 1), MaxButtonsPerRow);
        }

        /// <summary>Number of rows after wrapping.</summary>
        internal static int ButtonRows(int totalCount)
        {
            int columns = ButtonColumns(totalCount);
            return (int)Math.Ceiling(Math.Max(totalCount, 1) / (double)columns);
        }

        /// <summary>Actual height of the top button container (vanilla fixed 54px, now grows with rows).</summary>
        internal static float TopRowHeight(int totalCount)
        {
            return TopRowHeightBase + (ButtonRows(totalCount) - 1) * TopRowHeightStep;
        }

        /// <summary>Vertical position of the top button container; the center moves up by half the added height, so the bottom edge stays put and it grows upward.</summary>
        internal static float TopRowY(int totalCount)
        {
            return 134f + (ButtonRows(totalCount) - 1) * (TopRowHeightStep / 2f);
        }

        /// <summary>Fixes the left alignment of a last row that is not full by recomputing x so it is centered; idempotent.</summary>
        internal static void CenterTopRow(SceneTitleTemp instance)
        {
            BtnContainerRadio<aBtn> con = instance != null ? instance.BConTop : null;
            if (con == null)
            {
                return;
            }

            int total = con.Length;
            if (total <= 0)
            {
                return;
            }

            int clms = ButtonColumns(total);
            int rem = total % clms;
            if (rem == 0 || clms <= 1)
            {
                return;
            }

            ObjCarrierCon carrier = con.getBaseCarr();
            if (carrier == null)
            {
                return;
            }

            float colStart = (clms - rem) / 2f;
            for (int k = 0; k < rem; k++)
            {
                aBtn btn = con.Get(total - rem + k);
                if (btn == null)
                {
                    continue;
                }

                float col = colStart + k;
                float x = carrier.conbase_x + (-0.5f + col / (clms - 1)) * carrier.bounds_w;
                Vector3 localPosition = btn.transform.localPosition;
                btn.transform.localPosition = new Vector3(x, localPosition.y, localPosition.z);
            }
        }
    }
}
