// Link-compiled into CradleToolkit: may only use the base class library (BCL), no runtime types from the game, Unity or CradleLoader.
namespace CradleLoader.Localization
{
    /// <summary>
    /// The single implementation of the localization key convention for "display strings", matching the game: a leading <c>&amp;&amp;</c> marks a localization key; everything else (including a single <c>&amp;</c>) is literal text.
    /// Unlike the game's inline syntax (<c>TX.ReplaceTX</c>), the whole text after <c>&amp;&amp;</c> is taken as the key, not cut at the first non letter/digit/underscore;
    /// but for the same key to work in vanilla controls too, keys should only contain letters, digits and underscores (e.g. <c>mymod_ok</c>).
    /// Localization lookup (<see cref="LocalizationAPI"/>) and every module's text handling use this check.
    /// </summary>
    public static class LocalizedString
    {
        /// <summary>Prefix of localization keys.</summary>
        public const string Prefix = "&&";

        /// <summary>Returns true when <paramref name="raw"/> is a localization key (starts with <c>&amp;&amp;</c>, non-empty key); <paramref name="key"/> is everything after the prefix.</summary>
        public static bool TryGetKey(string raw, out string key)
        {
            key = null;

            // Length <= 2 rules out null, the empty string and a lone "&&".
            if (raw == null || raw.Length <= Prefix.Length || !raw.StartsWith(Prefix, System.StringComparison.Ordinal))
            {
                return false;
            }

            key = raw.Substring(Prefix.Length);
            return true;
        }
    }
}
