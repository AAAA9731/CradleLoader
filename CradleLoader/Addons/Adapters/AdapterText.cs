namespace CradleLoader.Addons.Adapters
{
    internal static class AdapterText
    {
        /// <summary>Text in definitions: <c>&amp;&amp;key</c> is evaluated through <c>CLAPI.Localization.Text</c> (the game's text table first, then string tables and .clang); anything else shows as is. Uses fallback for blank text, an empty result or an exception.</summary>
        internal static string Resolve(string text, string fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback ?? string.Empty;
            try
            {
                string value = CLAPI.Localization.Text(text);
                return string.IsNullOrEmpty(value) ? fallback ?? text : value;
            }
            catch { return fallback ?? text; }
        }
    }
}
