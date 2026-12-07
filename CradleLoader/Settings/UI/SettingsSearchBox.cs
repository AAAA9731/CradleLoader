using CradleLoader.Localization;
using XX;
using CradleLoader.Infra;

namespace CradleLoader.Settings.UI
{
    /// <summary>
    /// The search bar at the bottom of the settings screen; drawing is in <see cref="CLSearchRow"/>, and this class only handles the bar height and wiring to <see cref="SettingsSearchFilter"/>.
    /// The title screen and the ESC menu share one static instance, since only one settings screen stands at a time.
    /// </summary>
    internal static class SettingsSearchBox
    {
        /// <summary>Search bar height; both sides (title screen, in-game menu) align to it so it shows as the same bar.</summary>
        internal const float StripHeight = 42f;

        /// <summary>Gap between the search bar and the settings panel. 6 matches the <c>margin_h</c> of the game menu's sub-area.</summary>
        internal const float StripGap = 6f;

        /// <summary>Row height and row spacing of the game's <c>UiGameMenuTopTab</c>, used to solve for <see cref="SubareaRowScale"/>.</summary>
        const float SubareaRowHeight = 32f;
        const float SubareaMarginH = 6f;

        /// <summary>Row height scale of the game menu's bottom sub-area, solved from the game's conversion formula so the sub-area height equals <see cref="StripHeight"/>.</summary>
        internal static float SubareaRowScale =>
            (StripHeight + SubareaMarginH) / (SubareaRowHeight + SubareaMarginH);

        static readonly CLSearchRow row = new CLSearchRow(
            "plrs:settings:search", SearchStrings.HintSettings, Filter);

        /// <summary>Filters and returns the match count for the search bar's status text.</summary>
        static int Filter(string query)
        {
            SettingsSearchFilter.Apply(query);
            return SettingsSearchFilter.MatchCount;
        }

        /// <summary>Draws the search bar into <paramref name="box"/>; the caller must ensure the designer is <c>init()</c>ed and there really is something to search.</summary>
        internal static void Build(Designer box) => row.Build(box);

        /// <summary>Clears the search and restores all struck-through items. Called when the settings screen closes.</summary>
        internal static void Reset() => row.Reset();

        /// <summary>The screen is gone entirely: releases references to the controls.</summary>
        internal static void Forget() => row.Forget();
    }
}
