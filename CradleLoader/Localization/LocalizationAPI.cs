using System;
using System.Collections.Generic;
using XX;

namespace CradleLoader.Localization
{
    /// <summary>
    /// Evaluates display strings; get it from <see cref="CLAPI.Localization"/>. Same convention as the game: <c>&amp;&amp;key</c> is a localization key, everything else is shown as is (see <see cref="LocalizedString"/>).
    /// Key lookup prefers the game: if the game's own text table (current language → English → default language) has the key it is used; only otherwise is CradleLoader's string table checked.
    /// There is a single string table: CradleLoader's built-in strings (registered in <c>Plugin.Awake</c>), mod <c>.clang</c> strings, strings mods register with <c>Register</c>,
    /// and custom magic menu names are all in it; mods provide translations with <c>.clang</c>, or with <c>Register</c> in code carrying text for each language.
    /// Mods writing their own code use <c>Register</c>, <c>Get</c>, <c>TryGet</c> and <c>Contains</c> through <c>CLAPI.Localization</c>.
    /// </summary>
    public sealed class LocalizationAPI
    {
        internal LocalizationAPI() { }

        /// <summary>key (without <c>&amp;&amp;</c>) → string. Written only at startup and during content registration, read-only afterwards.</summary>
        readonly Dictionary<string, LocalizedText> texts = new(StringComparer.Ordinal);

        /// <summary>Keys already reported as "clashing with a game key"; each is reported once.</summary>
        readonly HashSet<string> reportedCollisions = new(StringComparer.Ordinal);

        /// <summary>True while the current thread is resolving an alias; <c>&amp;&amp;</c> text met meanwhile is returned as is, preventing A→B→A loops.</summary>
        [ThreadStatic] private static bool resolvingAlias;

        /// <summary>
        /// Evaluates a "display string" to its final text: with a leading <c>&amp;&amp;</c> the rest is looked up as a key, otherwise it is returned as is; returns null when <paramref name="raw"/> is null.
        /// Lookup order: the game's text table → CradleLoader's string table → the key itself (showing the key as fallback makes missing registrations easy to find).
        /// </summary>
        public string Text(string raw)
        {
            if (!LocalizedString.TryGetKey(raw, out string key))
            {
                return raw;
            }

            return Lookup(key, out string text) ? text : key;
        }

        /// <summary>
        /// Gets text in the current game language, in the same lookup order as <see cref="Text"/>: the game's text table if it has the key, otherwise CradleLoader's string table; returns <c>false</c> when neither has it (unlike <see cref="Text"/>, it does not fall back to showing the key).
        /// <paramref name="key"/> may be a bare key or <c>&amp;&amp;key</c>; keys use only letters, digits and underscores and carry a mod name prefix (e.g. <c>mymod_ok</c>) to avoid clashing with the game or other mods.
        /// The game wins: when both have the same key, the game's text is shown. The clash warning is logged the first time the key is looked up (once per key), not at registration.
        /// </summary>
        public bool TryGet(string key, out string text) => Lookup(BareKey(key), out text);

        /// <summary>
        /// Gets text in the current game language, in the same lookup order as <see cref="TryGet"/> (game first). Returns <c>null</c> (not an empty string) when not found.
        /// For the form of <paramref name="key"/> and key rules see <see cref="TryGet"/>.
        /// </summary>
        public string Get(string key) => TryGet(key, out string text) ? text : null;

        /// <summary>
        /// Returns <c>true</c> when the game's text table or CradleLoader's string table has this key, in the same lookup order as <see cref="TryGet"/> (game first).
        /// For the form of <paramref name="key"/> and key rules (letters, digits, underscores, mod name prefix) see <see cref="TryGet"/>.
        /// </summary>
        public bool Contains(string key) => TryGet(key, out _);

        /// <summary>
        /// Registers one string (for mods writing their own code; code generated from <c>.clang</c> also goes through here).
        /// <paramref name="key"/> uses only letters, digits and underscores and carries a mod name prefix (e.g. <c>mymod_ok</c>); a bare key or <c>&amp;&amp;key</c> both work.
        /// <paramref name="neutralValue"/> is the text shown when no language overrides it; English is recommended.
        /// <paramref name="values"/> maps language codes to text (language codes are case-insensitive; null values count as empty, i.e. that language has none and the fallback text is used); may be null.
        /// Only the first registration of a key counts; later ones log a warning and are dropped.
        /// </summary>
        public void Register(string key, string neutralValue, IReadOnlyDictionary<string, string> values)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            var text = new LocalizedText(neutralValue);
            if (values != null)
            {
                foreach (KeyValuePair<string, string> kv in values)
                {
                    // Normalize null strings to empty: an empty string counts as missing on lookup and falls back to the neutral value.
                    text[kv.Key] = kv.Value ?? "";
                }
            }

            Register(key, text);
        }

        /// <summary>Looks up a bare key with <c>&amp;&amp;</c> already stripped in "game text table → string table" order; shared by <see cref="Text"/> and <see cref="TryGet"/>.</summary>
        bool Lookup(string key, out string text)
        {
            if (string.IsNullOrEmpty(key))
            {
                text = null;
                return false;
            }

            // Goes through TX.getTX: Patch_TX_getTX answers there in "game first, then string table" order, the same path as &&key in vanilla controls.
            // Skip the game when its text table is not built yet (TxCon is null); even once built it may throw (very early), so catch it to avoid breaking the whole UI and fall back to the string table only.
            if (TX.TxCon != null)
            {
                try
                {
                    TX tx = TX.getTX(key, no_make: true, no_error: true);
                    if (tx != null)
                    {
                        text = tx.text;
                        return true;
                    }
                }
                catch (Exception e)
                {
                    Plugin.Logger?.LogWarning($"[CradleLoader] The vanilla lookup threw while querying localization key \"{key}\": {e.Message}");
                }
            }

            return TryResolve(key, out text);
        }

        /// <summary>Array version of <see cref="Text"/>; null in, null out.</summary>
        public string[] TextAll(string[] raw)
        {
            if (raw == null)
            {
                return null;
            }

            var result = new string[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                result[i] = Text(raw[i]);
            }

            return result;
        }

        /// <summary>
        /// Registers one string in the string table. <paramref name="key"/> may be a bare key or <c>&amp;&amp;key</c>.
        /// Only the first registration of a key counts: CradleLoader's built-in strings are registered in <c>Plugin.Awake</c> before any <c>.clang</c>, so mods cannot replace them; later ones log a warning and are dropped.
        /// </summary>
        /// <param name="key">String key, bare or with the <c>&amp;&amp;</c> prefix; does nothing when empty.</param>
        /// <param name="text">Text in each language; does nothing when null.</param>
        /// <param name="source">Log prefix naming who is registering.</param>
        internal void Register(string key, LocalizedText text, string source = "[CradleLoader]")
        {
            key = BareKey(key);
            if (string.IsNullOrEmpty(key) || text == null)
            {
                return;
            }

            if (texts.ContainsKey(key))
            {
                Plugin.Logger?.LogWarning($"{source} The localization key \"{key}\" is registered more than once; the first text is kept.");
                return;
            }

            texts.Add(key, text);
        }

        /// <summary>
        /// Registers one CradleLoader built-in string; all four languages are required: English (the fallback, also shown for other languages), Simplified Chinese, Traditional Chinese, Japanese.
        /// <paramref name="key"/> is the <c>&amp;&amp;key</c> constant from a string table.
        /// </summary>
        internal void Register(string key, string en, string zh, string zhTc, string ja)
        {
            Register(key, new LocalizedText(en)
            {
                ["zh"] = zh,
                ["zh-tc"] = zhTc,
                ["ja"] = ja,
            });
        }

        /// <summary>
        /// Looks up the string table only, not the game's table; <paramref name="locale"/> defaults to the current game language; <paramref name="raw"/> is <c>&amp;&amp;key</c>.
        /// Used by the title screen notices: they must display even when localization itself breaks, and the mod environment notice also picks strings by the language chosen on the page.
        /// Returns the key itself when not registered, so missing registrations are easy to spot.
        /// </summary>
        internal string Builtin(string raw, string locale = null)
        {
            string key = BareKey(raw);
            return key != null && texts.TryGetValue(key, out LocalizedText text) ? text.Pick(locale ?? Locales.Current) : key;
        }

        /// <summary>Looks up the string table (bare key) in the current game language without the game's table; when the string is <c>&amp;&amp;key</c> it is resolved again through <see cref="Text"/>, which does check the game's table. Used by <see cref="Patch.Patch_TX_getTX"/> and <c>Lookup</c>.</summary>
        internal bool TryResolve(string key, out string text)
        {
            if (key != null && texts.TryGetValue(key, out LocalizedText entry))
            {
                text = entry.Pick(Locales.Current);

                // Custom magic names written as &&key must follow the game language, hence the extra level of resolution.
                if (!resolvingAlias && LocalizedString.TryGetKey(text, out string other) && other != key)
                {
                    resolvingAlias = true;
                    try
                    {
                        text = Text(text);
                    }
                    finally
                    {
                        resolvingAlias = false;
                    }
                }

                return true;
            }

            text = null;
            return false;
        }

        /// <summary>Called by <see cref="Patch.Patch_TX_getTX"/> when the game's text table already has <paramref name="key"/>: if the string table also has the key, logs a warning (once per key); the game's text wins.</summary>
        internal void ReportVanillaCollision(string key)
        {
            if (!texts.ContainsKey(key))
            {
                return;
            }

            lock (reportedCollisions)
            {
                if (!reportedCollisions.Add(key))
                {
                    return;
                }
            }

            Plugin.Logger?.LogWarning($"[CradleLoader] The localization key \"{key}\" also exists in the game's own text tables; the game's text is used. Rename the key (e.g. prefix it with your mod name).");
        }

        static string BareKey(string raw) => LocalizedString.TryGetKey(raw, out string key) ? key : raw;
    }
}
