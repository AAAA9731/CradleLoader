namespace CradleLoader.Localization
{
    /// <summary>
    /// Single registration point for CradleLoader's built-in strings (core and modules), called once by <c>Plugin.Awake</c> before any <c>.clang</c>, so built-in strings cannot be replaced by mod keys with the same name.
    /// Every string table (<c>*Strings</c> class) follows the same pattern:
    /// <list type="bullet">
    /// <item>The constants are display strings <c>&amp;&amp;key</c>, with keys of lowercase letters, digits and underscores starting with <c>cl_</c> (the game's inline <c>&amp;&amp;key</c> syntax only accepts these characters);</item>
    /// <item>one <c>Register(LocalizationAPI)</c> that fills in English, Simplified Chinese, Traditional Chinese and Japanese with <see cref="LocalizationAPI.Register(string, string, string, string, string)"/>;</item>
    /// <item>values are always looked up with <c>CLAPI.Localization.Text(constant)</c> on use, never cached, so they follow the language the player can switch at any time.</item>
    /// </list>
    /// </summary>
    internal static class BuiltinTexts
    {
        internal static void RegisterAll()
        {
            LocalizationAPI loc = CLAPI.Localization;

            CLStrings.Register(loc);
            Title.NoticeStrings.Register(loc);
            Infra.SearchStrings.Register(loc);
            Loader.ModManagerStrings.Register(loc);
            Save.SaveStrings.Register(loc);
        }
    }
}
