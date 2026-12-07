using System;
using System.Collections.Generic;

namespace CradleLoader.Localization
{
    /// <summary>Rules for language code values, shared by built-in strings and <c>.clang</c>.</summary>
    internal static class Locales
    {
        /// <summary>Family key of the game's default language (Japanese); see <c>localization/___family__.txt</c>.</summary>
        internal const string DefaultFamily = "_";

        /// <summary>
        /// Picks a string from <paramref name="values"/> by language code: exact match → drop one level at <c>-</c> (<c>"zh-cn"</c>→<c>"zh"</c>)
        /// → the game's default language <c>"_"</c> counts as <c>"ja"</c>. An empty string counts as missing. Returns null when none matches; the caller decides the fallback text.
        /// </summary>
        internal static string Pick(IReadOnlyDictionary<string, string> values, string locale)
        {
            if (values == null || values.Count == 0 || string.IsNullOrEmpty(locale))
            {
                return null;
            }

            if (TryGet(values, locale, out string value))
            {
                return value;
            }

            int dash = locale.IndexOf('-');
            if (dash > 0 && TryGet(values, locale.Substring(0, dash), out value))
            {
                return value;
            }

            return locale == DefaultFamily && TryGet(values, "ja", out value) ? value : null;
        }

        /// <summary>Current game language; null when it cannot be read very early in startup (treated as an unknown language).</summary>
        internal static string Current
        {
            get
            {
                try
                {
                    return CLAPI.Game.Localization.CurrentLocale;
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        static bool TryGet(IReadOnlyDictionary<string, string> values, string locale, out string value)
        {
            return values.TryGetValue(locale, out value) && !string.IsNullOrEmpty(value);
        }
    }
}
