using System;
using System.Collections.Generic;

namespace CradleLoader.Infra
{
    /// <summary>
    /// Matching rules of the search box (shared by the settings UI and the mod manager); string checks only. Callers must pass display strings already evaluated in the current language (not localization keys or other languages' translations), so only the text the player sees is searchable.
    /// </summary>
    internal static class SearchQuery
    {
        /// <summary>Splits the query into conditions (whitespace-separated, AND semantics); an empty array means no query, i.e. everything matches.</summary>
        internal static string[] Tokenize(string query)
        {
            if (string.IsNullOrEmpty(query))
            {
                return [];
            }

            // Full-width spaces are separators too: Chinese and Japanese IMEs often type them.
            string[] parts = query.ToLowerInvariant().Split([' ', '\t', '\u3000'], StringSplitOptions.RemoveEmptyEntries);
            return parts;
        }

        /// <summary>
        /// Whether <paramref name="haystack"/> satisfies all <paramref name="tokens"/>.
        /// Always true when <paramref name="tokens"/> is empty (no query).
        /// </summary>
        internal static bool Matches(string haystack, IReadOnlyList<string> tokens)
        {
            if (tokens == null || tokens.Count == 0)
            {
                return true;
            }

            if (string.IsNullOrEmpty(haystack))
            {
                return false;
            }

            string lower = haystack.ToLowerInvariant();

            for (int i = 0; i < tokens.Count; i++)
            {
                if (!MatchesOne(lower, tokens[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Matches when any single one of <paramref name="haystacks"/> satisfies all conditions (conditions cannot be spread across strings).</summary>
        internal static bool MatchesAny(IReadOnlyList<string> tokens, params string[] haystacks)
        {
            if (tokens == null || tokens.Count == 0)
            {
                return true;
            }

            for (int i = 0; i < haystacks.Length; i++)
            {
                if (Matches(haystacks[i], tokens))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Checks one condition: substring first, then falls back to a fuzzy match where the characters only need to appear in order. <paramref name="haystack"/> must already be lowercase.</summary>
        static bool MatchesOne(string haystack, string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                return true;
            }

            if (haystack.IndexOf(token, StringComparison.Ordinal) >= 0)
            {
                return true;
            }

            int t = 0;
            for (int h = 0; h < haystack.Length && t < token.Length; h++)
            {
                if (haystack[h] == token[t])
                {
                    t++;
                }
            }

            return t == token.Length;
        }
    }
}
