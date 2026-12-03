using System;
using CradleLoader.Drawing;

namespace CradleLoader.Infra
{
    /// <summary>
    /// CradleLoader 自建 UI 与 Drawing Screen 平面的 z 值约定。游戏 UI 全在同一个 render queue，
    /// 按 z 从大到小画（z 越小越靠前，z 相同时先后不确定），没有 Canvas/sortingOrder。标题场景的 z：logo +0.1、
    /// 常驻文本 0、BxCon -0.125、语言按钮 -0.2、全屏覆盖层 -1 及更前。
    /// </summary>
    /// <remarks>
    /// 从后往前：Drawing <see cref="DrawPlane.Background"/>（-0.05 起）→ 标题按钮 → <see cref="DrawPlane.Hud"/>（-0.3 起）
    /// → 自建窗口 <see cref="Window"/>（-0.5，同一窗口族里每多一个窗口再往前 0.008）→ <see cref="DrawPlane.Overlay"/>（-0.8 起）→ 全屏覆盖层。
    /// </remarks>
    internal static class UiDepth
    {
        /// <summary>CradleLoader 自建窗口（模组管理页、CUI 窗口）在标题场景里的宿主 z；-0.5 盖住常驻 UI 又不越过全屏覆盖层，与原版 <c>UiGMC.BxR</c> 取值一致。</summary>
        internal const float Window = -0.5f;

        /// <summary>Drawing Screen <see cref="DrawPlane.Background"/> 平面 z 带的后沿：在常驻文本之前、标题按钮之后。</summary>
        internal const float ScreenBackground = -0.05f;

        /// <summary>Drawing Screen <see cref="DrawPlane.Hud"/> 平面 z 带的后沿：在标题按钮之前、自建窗口之后。</summary>
        internal const float ScreenHud = -0.3f;

        /// <summary>Drawing Screen <see cref="DrawPlane.Overlay"/> 平面 z 带的后沿：在自建窗口之前、全屏覆盖层之后。</summary>
        internal const float ScreenOverlay = -0.8f;

        /// <summary>每个 Screen 平面 z 带的长度（往前，即 z 减小的方向）；平面上的 Surface 均分这一段。</summary>
        internal const float ScreenPlaneDepth = 0.05f;

        /// <summary>钉住深度的 Screen Surface（见 <c>DrawingSurface.PinScreenDepth</c>）占的 z 带长度；小于窗口族的窗口间距 0.008。</summary>
        internal const float PinnedSurfaceDepth = 0.001f;

        /// <summary>CUI 的叠放层级（<c>CUIRuntime.Layer</c>）每高一级，窗口往前移多少。</summary>
        internal const float CuiLayerStep = 0.05f;

        /// <summary>CUI 的最高层级：<see cref="Window"/> 往前 4 级是 -0.7，还在 <see cref="ScreenOverlay"/> 之后。</summary>
        internal const int CuiMaxLayer = 4;

        /// <summary>CUI 自定义控件的内容比它的占位控件再往前多少，盖住占位控件又不越过叠在上面的下一个窗口。</summary>
        internal const float CustomControlLift = 0.002f;

        /// <summary>Screen 平面 z 带的后沿。</summary>
        internal static float ScreenPlaneBackZ(DrawPlane plane) => plane switch
        {
            DrawPlane.Background => ScreenBackground,
            DrawPlane.Hud => ScreenHud,
            DrawPlane.Overlay => ScreenOverlay,
            _ => throw new NotSupportedException($"{plane} is not a valid Screen plane."),
        };
    }
}
