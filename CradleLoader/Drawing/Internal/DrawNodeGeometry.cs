using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// Screen/Map 两个后端共用的节点级变换换算。Drawing 对外的长度一律是像素（Y 向上），
    /// 与原版一致按 <see cref="IN.ppu"/> 像素 = 1 Unity 单位换算；这里产出的矩阵都是 Unity 单位，
    /// 与 <c>MeshDrawer</c> 内部的变换矩阵、GameObject 的 localPosition 同一套单位。
    /// </summary>
    internal static class DrawNodeGeometry
    {
        /// <summary>像素坐标 → Unity 单位（Z 为 0）。</summary>
        internal static Vector3 ToUnits(DrawPoint point) => new Vector3(point.X * IN.ppur, point.Y * IN.ppur, 0f);

        /// <summary>节点的本地变换 → Unity 矩阵：按 T·R·S 组合，平移从像素换算成 Unity 单位，Z 恒为 0（深度由各后端自己决定）。</summary>
        internal static Matrix4x4 ToMatrix(DrawTransform transform) => Matrix4x4.TRS(
            ToUnits(transform.Translation),
            Quaternion.Euler(0f, 0f, transform.Rotation * Mathf.Rad2Deg),
            new Vector3(transform.ScaleX, transform.ScaleY, 1f));

        /// <summary>只含旋转和缩放的节点矩阵：Map 后端把平移交给 EffectItem 的位置，复制几何时不能再平移一次。</summary>
        internal static Matrix4x4 ToRotationScaleMatrix(DrawTransform transform) => Matrix4x4.TRS(
            Vector3.zero,
            Quaternion.Euler(0f, 0f, transform.Rotation * Mathf.Rad2Deg),
            new Vector3(transform.ScaleX, transform.ScaleY, 1f));
    }
}
