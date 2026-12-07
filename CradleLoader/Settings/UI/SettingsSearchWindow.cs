using nel;
using UnityEngine;
using XX;
using CradleLoader.Infra;

namespace CradleLoader.Settings.UI
{
    /// <summary>
    /// The search box window at the bottom of the title screen settings page; there is no ready slot there, so it builds its own designer into the strip freed by shortening the panel (the in-game ESC menu uses the game's "bottom sub-area" mechanism instead).
    /// Known limitation: this window is not in <c>BxR</c>'s button navigation chain, so the title screen search box can only be opened with the mouse.
    /// </summary>
    internal static class SettingsSearchWindow
    {
        const string DesignerName = "CLSettingsSearch";

        /// <summary>Appear animation: direction 0 + offset 50, same as the game's settings panel <c>BxR.positionD(-190, cfg_y, 0, 50f)</c>.</summary>
        const int AppearDir = 0;
        const float AppearLen = 50f;

        static GameObject host;
        static UiBoxDesignerFamily family;
        static UiBoxDesigner designer;

        /// <summary>The last placement position, so <see cref="Resume"/> can light it up in place.</summary>
        static float lastX;
        static float lastY;

        /// <summary>Whether to build the search box window on the title screen; the in-game menu uses the game's bottom sub-area instead.</summary>
        internal static bool Wanted(bool isTitle)
            => isTitle;

        /// <summary>Total space taken from the panel: the search bar itself + the gap between it and the panel.</summary>
        static float Take => SettingsSearchBox.StripHeight + SettingsSearchBox.StripGap;

        /// <summary>Shortens the game's settings panel from the bottom to free a strip for the search bar; the top edge stays, so the center moves up by half the height reduction.</summary>
        internal static void ShrinkPanel(UiBoxDesigner panel)
        {
            float y = panel.getBox().get_deperture_y();

            // The width must be passed back unchanged: with the UiBoxDesigner override, 0 is taken as a real width of 0, not "unchanged".
            panel.WH(panel.w, panel.h - Take);
            panel.positionD(panel.getBox().get_deperture_x(), y + Take / 2f, AppearDir, AppearLen);
        }

        /// <summary>Places the search box in the strip freed by <paramref name="panel"/> (the panel is already shortened; computed from its bottom edge); called when the title screen <c>UiCFG</c> finishes construction.</summary>
        internal static void ShowUnder(UiBoxDesigner panel)
        {
            float y = panel.getBox().get_deperture_y() - panel.h / 2f
                      - SettingsSearchBox.StripGap - SettingsSearchBox.StripHeight / 2f;

            Show(panel.getBox().get_deperture_x(), y, panel.w);
        }

        static void Show(float x, float y, float width)
        {
            Ensure(width);

            lastX = x;
            lastY = y;

            designer.Clear();
            designer.init();
            SettingsSearchBox.Build(designer);

            family.activate();
            designer.positionD(x, y, AppearDir, AppearLen);
        }

        /// <summary>Used on returning from the key config page: the content is still there and only the window needs lighting up; does nothing if there is nothing to light up.</summary>
        internal static void Resume()
        {
            // A null designer means the settings screen has not been opened on the title screen this session.
            if (designer == null)
            {
                return;
            }

            family.activate();
            designer.positionD(lastX, lastY, AppearDir, AppearLen);
        }

        internal static void Hide()
        {
            family?.deactivate();
        }

        /// <summary>Builds the window on first call; afterwards only follows changes in panel width.</summary>
        static void Ensure(float width)
        {
            if (designer != null)
            {
                // The game hard-codes the panel width to 630, so it should not change; if it does, follow it to stay aligned.
                if (designer.w != width)
                {
                    designer.WH(width, SettingsSearchBox.StripHeight);
                }

                return;
            }

            host = new GameObject("CradleLoader.SettingsSearch");
            Object.DontDestroyOnLoad(host);
            // Same layer as the mod manager: covers the title screen's persistent UI without going above full-screen overlays.
            IN.setZ(host.transform, UiDepth.Window);

            family = host.AddComponent<UiBoxDesignerFamily>();
            designer = family.Create(
                DesignerName, 0f, 0f, width, SettingsSearchBox.StripHeight,
                -1, 30f, UiBoxDesignerFamily.MASKTYPE.BOX);

            designer.use_scroll = false;
            designer.getBox().frametype = UiBox.FRAMETYPE.MAIN;
            // A flat strip; the top/bottom margin must be smaller than the default 11, or the 24-high input field will not fit.
            designer.margin_in_tb = 6f;
            designer.margin_in_lr = 24f;
            designer.item_margin_x_px = 6f;
        }
    }
}
