using System;
using CradleLoader.Drawing;

namespace CradleLoader.Infra
{
    /// <summary>
    /// z value conventions for CradleLoader's own UI and Drawing Screen planes. All game UI is in one render queue,
    /// drawn from larger to smaller z (smaller z is in front; order is undefined for equal z), with no Canvas/sortingOrder. z on the title scene: logo +0.1,
    /// persistent text 0, BxCon -0.125, language button -0.2, full-screen overlays -1 and further in front.
    /// </summary>
    /// <remarks>
    /// Back to front: Drawing <see cref="DrawPlane.Background"/> (from -0.05) → title buttons → <see cref="DrawPlane.Hud"/> (from -0.3)
    /// → own windows <see cref="Window"/> (-0.5, each extra window in the same window family 0.008 further in front) → <see cref="DrawPlane.Overlay"/> (from -0.8) → full-screen overlays.
    /// </remarks>
    internal static class UiDepth
    {
        /// <summary>Host z of CradleLoader's own windows (mod manager, CUI windows) on the title scene; -0.5 covers the persistent UI without passing full-screen overlays, the same value as the game's <c>UiGMC.BxR</c>.</summary>
        internal const float Window = -0.5f;

        /// <summary>Back edge of the Drawing Screen <see cref="DrawPlane.Background"/> plane's z band: in front of persistent text, behind title buttons.</summary>
        internal const float ScreenBackground = -0.05f;

        /// <summary>Back edge of the Drawing Screen <see cref="DrawPlane.Hud"/> plane's z band: in front of title buttons, behind own windows.</summary>
        internal const float ScreenHud = -0.3f;

        /// <summary>Back edge of the Drawing Screen <see cref="DrawPlane.Overlay"/> plane's z band: in front of own windows, behind full-screen overlays.</summary>
        internal const float ScreenOverlay = -0.8f;

        /// <summary>Length of each Screen plane's z band (forward, i.e. towards smaller z); Surfaces on the plane split it evenly.</summary>
        internal const float ScreenPlaneDepth = 0.05f;

        /// <summary>Length of the z band taken by a Screen Surface with pinned depth (see <c>DrawingSurface.PinScreenDepth</c>); less than the 0.008 window spacing of a window family.</summary>
        internal const float PinnedSurfaceDepth = 0.001f;

        /// <summary>
        /// How far in front of CUI windows confirmation dialogs (CuiDialog) are: <see cref="Window"/> forward to -0.75, still behind <see cref="ScreenOverlay"/>.
        /// Canvas stacking and custom controls in CUI windows stay within 0.05 in front of the window, so they cannot cover the dialog.
        /// </summary>
        internal const float CuiDialogLift = 0.25f;

        /// <summary>How far in front of its placeholder control a CUI custom control's content is: covers the placeholder without passing the next window stacked on top.</summary>
        internal const float CustomControlLift = 0.002f;

        /// <summary>Back edge of a Screen plane's z band.</summary>
        internal static float ScreenPlaneBackZ(DrawPlane plane) => plane switch
        {
            DrawPlane.Background => ScreenBackground,
            DrawPlane.Hud => ScreenHud,
            DrawPlane.Overlay => ScreenOverlay,
            _ => throw new NotSupportedException($"{plane} is not a valid Screen plane."),
        };
    }
}
