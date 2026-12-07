using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// Node-level transform conversion shared by the Screen and Map backends. Drawing's public lengths are always pixels (Y up),
    /// converted as in the game at <see cref="IN.ppu"/> pixels = 1 Unity unit; the matrices produced here are in Unity units,
    /// the same units as <c>MeshDrawer</c>'s internal transform matrix and a GameObject's localPosition.
    /// </summary>
    internal static class DrawNodeGeometry
    {
        /// <summary>Pixel coordinates → Unity units (Z is 0).</summary>
        internal static Vector3 ToUnits(DrawPoint point) => new Vector3(point.X * IN.ppur, point.Y * IN.ppur, 0f);

        /// <summary>Node local transform → Unity matrix: composed as T·R·S, translation converted from pixels to Unity units, Z always 0 (depth is up to each backend).</summary>
        internal static Matrix4x4 ToMatrix(DrawTransform transform) => Matrix4x4.TRS(
            ToUnits(transform.Translation),
            Quaternion.Euler(0f, 0f, transform.Rotation * Mathf.Rad2Deg),
            new Vector3(transform.ScaleX, transform.ScaleY, 1f));

        /// <summary>Node matrix with only rotation and scale: the Map backend puts translation on the EffectItem's position, so copying geometry must not translate again.</summary>
        internal static Matrix4x4 ToRotationScaleMatrix(DrawTransform transform) => Matrix4x4.TRS(
            Vector3.zero,
            Quaternion.Euler(0f, 0f, transform.Rotation * Mathf.Rad2Deg),
            new Vector3(transform.ScaleX, transform.ScaleY, 1f));
    }
}
