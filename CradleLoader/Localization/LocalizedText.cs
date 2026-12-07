using System;
using System.Collections.Generic;

namespace CradleLoader.Localization
{
    /// <summary>
    /// One multilingual string: a neutral fallback text plus per-language overrides. CradleLoader's string table (built-in strings, <c>.clang</c> strings) stores one per key.
    /// Language codes should match <c>CLAPI.Game.Localization.CurrentLocale</c>, case-insensitive; see <see cref="Pick"/> for the selection rules.
    /// </summary>
    public sealed class LocalizedText
    {
        readonly Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Creates a string; per-language overrides are added later with the indexer.</summary>
        /// <param name="neutral">Fallback text shown when no language matches; English is recommended; null counts as empty.</param>
        public LocalizedText(string neutral) => Neutral = neutral ?? "";

        /// <summary>Fallback text, never null.</summary>
        public string Neutral { get; }

        /// <summary>Override text for a language code; null when never registered.</summary>
        public string this[string locale]
        {
            get => locale != null && values.TryGetValue(locale, out string v) ? v : null;
            set
            {
                if (!string.IsNullOrEmpty(locale) && value != null)
                {
                    values[locale] = value;
                }
            }
        }

        /// <summary>Gets the text for a language code, with fallback rules from <see cref="Locales.Pick"/>; returns <see cref="Neutral"/> when none matches.</summary>
        internal string Pick(string locale) => Locales.Pick(values, locale) ?? Neutral;
    }
}
