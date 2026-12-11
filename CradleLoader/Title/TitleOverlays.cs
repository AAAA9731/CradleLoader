using nel.title;

namespace CradleLoader.Title
{
    /// <summary>Registry of one-time title-screen notices, asked in fixed priority order: modded-environment notice > mod load failures > errors in this run > update available.</summary>
    internal static class TitleOverlays
    {
        static readonly TitleNotice[] all =
        [
            CLModWarning.Instance,
            CLModLoadNotice.Instance,
            CLErrorNotice.Instance,
            CLUpdateNotice.Instance,
        ];

        /// <summary>Whether a notice currently occupies the title screen; updated each time <see cref="Gate"/> is asked, so no stale true is left behind.</summary>
        internal static bool IsShowing { get; private set; }

        /// <summary>Asks each page in turn; the first that returns true owns the current frame, so only one page shows at a time.
        /// Once the current page is chosen, all other pages (including earlier ones that returned false) call <see cref="TitleNotice.Hide"/> to remove their hosts,
        /// so a displaced page never overlaps the current one; a removed page is rebuilt by its own Gate on its next turn.</summary>
        internal static bool Gate(SceneTitleTemp scene)
        {
            TitleNotice shown = null;
            foreach (TitleNotice overlay in all)
            {
                if (overlay.Gate(scene))
                {
                    shown = overlay;
                    break;
                }
            }

            foreach (TitleNotice overlay in all)
            {
                if (overlay != shown)
                {
                    overlay.Hide();
                }
            }

            IsShowing = shown != null;
            return IsShowing;
        }

        /// <summary>Advances the fade-in of all pages once; pages not shown return immediately.</summary>
        internal static void AdvanceFade(float deltaSeconds)
        {
            foreach (TitleNotice overlay in all)
            {
                overlay.AdvanceFade(deltaSeconds);
            }
        }
    }
}
