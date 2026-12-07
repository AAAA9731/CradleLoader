using System;
using System.Collections.Generic;
using HarmonyLib;
using XX;

namespace CradleLoader.Localization.Patch
{
    /// <summary>
    /// Makes keys in CradleLoader's string table (built-in strings, <c>.clang</c>, custom magic menu names) available on every text lookup path in the game: <c>TX.Get</c>,
    /// the <c>&amp;&amp;key</c> syntax (<c>TX.ReplaceTX</c> / <c>STB.AddTxA</c>, used by main menu buttons and Designer button titles),
    /// <c>TX.GetA</c> and so on all end up calling <c>TX.getTX</c>, so the patch goes here rather than on <c>TX.Get</c>.
    /// The game wins: if the game's own tables (current language → English → default language, the game's fallback order) have the key, the game's path runs;
    /// only when none of the three has it is the string table checked, and a hit is returned directly so the game logs no "not found"; on a miss the game runs and logs its error as usual.
    /// Note: when the game parses <c>&amp;&amp;key</c>, the key only takes letters, digits and underscores (<c>TX.isWMatch</c>),
    /// so keys with dots are cut off; keys meant for vanilla controls may only use those three kinds of characters.
    /// </summary>
    [HarmonyPatch(typeof(TX), nameof(TX.getTX))]
    internal static class Patch_TX_getTX
    {
        /// <summary>One reused <see cref="TX"/> per key, refreshed with the current language's text on every hit.</summary>
        static readonly Dictionary<string, TX> entries = new(StringComparer.Ordinal);

        static bool Prefix(string title, bool no_make, TX.TXFamily NowFam, ref TX __result)
        {
            // Lookups with an explicit language family (including the game's own fallback recursion to the English/default family) and "create if missing" lookups pass through untouched; only "look up in the current language" is taken over.
            if (NowFam != null || !no_make || string.IsNullOrEmpty(title))
            {
                return true;
            }

            if (VanillaHas(title))
            {
                CLAPI.Localization.ReportVanillaCollision(title);
                return true;
            }

            if (!CLAPI.Localization.TryResolve(title, out string text))
            {
                return true;
            }

            lock (entries)
            {
                if (!entries.TryGetValue(title, out TX entry))
                {
                    entry = new TX(title);
                    entries.Add(title, entry);
                }

                entry.setContent(text);
                __result = entry;
            }

            return false;
        }

        /// <summary>
        /// Whether the game's <c>TX.getTX</c> finds this key in the current language. Same order as the game: the current language family; when it is not the default family, the English family (if present and not the current one); finally the default family.
        /// Treated as not found when the language tables are not built yet (current family is null).
        /// </summary>
        static bool VanillaHas(string title)
        {
            TX.TXFamily current = TX.TxCon;
            if (current == null)
            {
                return false;
            }

            if (current.Get(title) != null)
            {
                return true;
            }

            TX.TXFamily fallback = TX.TxConDef;
            if (current == fallback)
            {
                return false;
            }

            TX.TXFamily english = TX.TxConEng;
            if (english != null && english != current && english.Get(title) != null)
            {
                return true;
            }

            return fallback != null && fallback.Get(title) != null;
        }
    }
}
