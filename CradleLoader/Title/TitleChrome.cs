using nel.title;
using XX;

namespace CradleLoader.Title
{
    /// <summary>
    /// While a title notice is shown, sets <c>Designer.alpha = 0</c> on the vanilla language button <c>DsLang</c>, link buttons <c>DsLink</c> and hint text,
    /// because that hides them and disables their hit testing (<c>aBtn.clickable</c> checks Skin.alpha) with no side effects to undo.
    /// Keyboard/gamepad language switching bypasses hit testing and is blocked separately by <see cref="Patch.Patch_SceneTitleTemp_languageShift"/>. Must be reapplied every frame: vanilla rewrites these alphas every frame.
    /// </summary>
    internal static class TitleChrome
    {
        /// <summary>Title scene the current suppression belongs to; after the scene is rebuilt, the old scene's flag must not carry over.</summary>
        static SceneTitleTemp trackedScene;

        static bool suppressed;

        /// <summary>Call once per frame; while <paramref name="suppress"/> is true the decorations are hidden, and on the frame it turns false they are restored once and handed back to vanilla.</summary>
        internal static void Apply(SceneTitleTemp scene, bool suppress)
        {
            if (!ReferenceEquals(scene, trackedScene))
            {
                trackedScene = scene;
                suppressed = false;
            }

            if (suppress)
            {
                suppressed = true;
                SetAlpha(scene, 0f);
                return;
            }

            if (!suppressed)
            {
                return;
            }

            suppressed = false;

            // Restore to 1 rather than a saved value: by the time a notice appears these fade-ins have finished, so the value before suppression is always 1.
            SetAlpha(scene, 1f);
        }

        static void SetAlpha(SceneTitleTemp scene, float alpha)
        {
            // Language row (the row of language flag buttons at the bottom right).
            Designer lang = scene.DsLang;
            if (lang != null)
            {
                lang.alpha = alpha;
            }

            // The Discord / Twitter / Bilibili link buttons at the bottom left can also be clicked through the notice; suppress them too.
            Designer link = scene.DsLink;
            if (link != null)
            {
                link.alpha = alpha;
            }

            // The key hint line at the bottom center is not a button, just in the way: it overlaps the notice's own hint line and confuses.
            TextRenderer hint = scene.TxOnePoint;
            if (hint != null)
            {
                hint.alpha = alpha;
            }
        }
    }
}
