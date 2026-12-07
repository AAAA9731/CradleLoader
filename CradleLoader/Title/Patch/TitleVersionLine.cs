using nel.title;
using XX;

namespace CradleLoader.Title.Patch
{
    /// <summary>
    /// The single source of the <c>CradleLoader vX.Y.Z</c> line under the version text at the bottom right of the title screen; called by <c>initTitleLogo</c> and
    /// <c>fineTexts</c> to append it after the game resets <c>TxVer.text_content</c>. Both call sites come right after the vanilla
    /// assignment, so the text is always a freshly reset version string and a plain <c>+=</c> does not stack lines.
    /// </summary>
    internal static class TitleVersionLine
    {
        internal static void Append(SceneTitleTemp instance)
        {
            // When the player turns the feature off, simply do not append; no existing text needs erasing.
            if (!Settings.CLSettings.ShowTitleVersionLine)
            {
                return;
            }

            TextRenderer tx = instance?.TxVer;
            if (tx == null)
            {
                return;
            }

            tx.text_content += $"\n<font size=\"10\">{CradleLoader.Localization.CLStrings.ProductName} v{MyPluginInfo.PLUGIN_VERSION}</font>";
        }
    }
}
