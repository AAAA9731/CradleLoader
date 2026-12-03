using System;
using nel.title;
using UnityEngine;
using XX;

namespace CradleLoader.Title
{
    /// <summary>
    /// 标题画面顶部按钮行的布局：原版写死 4 个按钮单行铺满，<see cref="Patch.Patch_SceneTitleTemp_initButtons"/> 的转译改为按实际按钮数
    /// 调这里算列数、行数和容器位置，超过 <see cref="MaxButtonsPerRow"/> 自动换行。
    /// </summary>
    internal static class TitleMenuLayout
    {
        // 原版顶部按钮硬编码固定 4 个单行铺满；transpiler 改为读这里算出的列数，超限自动换行。

        /// <summary>顶部按钮单行最多显示的数量，超过后自动换行。</summary>
        internal const int MaxButtonsPerRow = 6;

        // 原版容器高度 54px = 按钮高度 30px + 上下边距各 12px；行间无额外间距，每多一行加一个按钮高度。
        const float TopRowHeightBase = 54f;
        const float TopRowHeightStep = 30f;

        /// <summary>按钮总数算出实际使用的列数：不超过 <see cref="MaxButtonsPerRow"/>，也不超过总数本身。</summary>
        internal static int ButtonColumns(int totalCount)
        {
            return Math.Min(Math.Max(totalCount, 1), MaxButtonsPerRow);
        }

        /// <summary>按钮换行后的实际行数。</summary>
        internal static int ButtonRows(int totalCount)
        {
            int columns = ButtonColumns(totalCount);
            return (int)Math.Ceiling(Math.Max(totalCount, 1) / (double)columns);
        }

        /// <summary>顶部按钮容器的实际高度（原版固定 54px，现按行数增长）。</summary>
        internal static float TopRowHeight(int totalCount)
        {
            return TopRowHeightBase + (ButtonRows(totalCount) - 1) * TopRowHeightStep;
        }

        /// <summary>顶部按钮容器的纵向定位；中心上移半个增高量，使底边位置不变、只向上变高。</summary>
        internal static float TopRowY(int totalCount)
        {
            return 134f + (ButtonRows(totalCount) - 1) * (TopRowHeightStep / 2f);
        }

        /// <summary>修正末行按钮数量不足整行时贴左对齐的问题，重算横坐标使其居中；幂等，可重复调用。</summary>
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
