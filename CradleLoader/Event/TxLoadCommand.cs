using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Better;
using HarmonyLib;
using nel;
using XX;

namespace CradleLoader.Events
{
    /// <summary>
    /// Built-in command <c>TX_LOAD</c>: the body after <c>TX_LOAD &lt;&lt;&lt;EOF [language key]</c> up to <c>EOF;</c> is in tx*.txt format and is passed to the game's <c>TX.readTexts</c>.
    /// When the language key is omitted or <c>*</c>, it is written to all languages. Overrides last for the game session; the original text is restored on new game and load.
    /// </summary>
    internal static class TxLoadCommand
    {
        private static readonly List<KeyValuePair<string, string>> Registry = new List<KeyValuePair<string, string>>();

        private static readonly Regex SectionPattern = new Regex(@"^/\*\s*_{3}\s*(\S+)", RegexOptions.Compiled);

        /// <summary>Consumes and applies the heredoc body. Preread and run each call it once, and both must consume the body.</summary>
        internal static void Handle(CsvReader r)
        {
            // Get the location before reading the body, so it points to the TX_LOAD line.
            string at = EventLine.At(EventLine.Where(r));
            string head = (r != null) ? r._1 : null;
            if (head == null || !head.StartsWith("<<<", StringComparison.Ordinal))
            {
                EventLog.Warn("TX_LOAD needs a here document: TX_LOAD <<<EOF" + at);
                return;
            }

            string term = head.Substring(3);
            if (term.Length > 0 && term[0] == '\'')
            {
                term = term.Substring(1);
            }

            if (term.Length > 0 && term[term.Length - 1] == '\'')
            {
                term = term.Substring(0, term.Length - 1);
            }

            term += ";";

            string fam = (r.clength >= 3) ? r.getIndex(2) : null;
            if (fam == "*" || fam == "")
            {
                fam = null;
            }

            var lines = new List<string>();
            bool closed = false;
            while (r.readCorrectly())
            {
                string s = r.getLastStrS().ToString() ?? "";
                if (s == term)
                {
                    closed = true;
                    break;
                }

                lines.Add(s);
            }

            if (!closed)
            {
                EventLog.Warn("TX_LOAD: missing terminator '" + term + "'" + at);
            }

            string body = string.Join("\n", lines.ToArray());
            // Replay (ReapplyAll) runs in registration order, which must match the order of the last runs: a body run again moves to the end
            // instead of staying where it was first registered, or after A, B, A a reload would show B.
            int index = -1;
            for (int i = 0; i < Registry.Count; i++)
            {
                if (Registry[i].Key == fam && Registry[i].Value == body)
                {
                    index = i;
                    break;
                }
            }

            if (index >= 0)
            {
                Registry.RemoveAt(index);
            }

            Registry.Add(new KeyValuePair<string, string>(fam, body));

            Apply(fam, body);
        }

        /// <summary>Clears all overrides on entering the game (new game or load) and has the game reread the original text.</summary>
        internal static void ResetForNewGame()
        {
            if (Registry.Count == 0)
            {
                return;
            }

            int n = Registry.Count;
            Registry.Clear();
            try
            {
                // reloadTx(false) reselects the language family from the system language, dropping the player's current language, so switch back after reloading.
                string family = TX.getCurrentFamilyName();
                TX.reloadTx(false);
                if (TX.getCurrentFamilyName() != family) TX.changeFamily(family);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "TX_LOAD reset");
            }

            EventLog.Info("TX_LOAD: cleared " + n + " override(s) on entering game.");
        }

        /// <summary>Reapplies all overrides after the game's <c>TX.reloadTx</c>.</summary>
        internal static void ReapplyAll()
        {
            for (int i = 0; i < Registry.Count; i++)
            {
                try
                {
                    Apply(Registry[i].Key, Registry[i].Value);
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, "TX_LOAD reapply");
                }
            }
        }

        private static void Apply(string fam, string body)
        {
            BDic<string, TX.TXFamily> all = TX.getWholeTextFamilyObject();
            if (all == null)
            {
                return;
            }

            string[] keys = ExtractKeys(body);
            int n = 0;
            foreach (KeyValuePair<string, TX.TXFamily> kv in all)
            {
                if (fam != null && kv.Key != fam)
                {
                    continue;
                }

                // readTexts appends, so clear the matching entries first or repeated runs stack up.
                for (int i = 0; i < keys.Length; i++)
                {
                    TX.getTX(keys[i], false, false, kv.Value).setContent("");
                }

                TX.readTexts(body, kv.Value);
                n++;
            }

            EventLog.Info("TX_LOAD: " + keys.Length + " key(s) -> " + n + " family(ies)" + ((fam != null) ? " [" + fam + "]" : ""));
        }

        // Keys listed by "&&key" lines and "/* ___ key ___ */" section headers in the body.
        private static string[] ExtractKeys(string body)
        {
            var keys = new List<string>();
            string[] lines = body.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith("&&", StringComparison.Ordinal))
                {
                    // Same as the game's TX.readTexts: after && skip whitespace, then take the word up to the next whitespace; keys may contain dots and other characters.
                    int s = 2;
                    while (s < t.Length && char.IsWhiteSpace(t[s]))
                    {
                        s++;
                    }

                    int e = s;
                    while (e < t.Length && !char.IsWhiteSpace(t[e]))
                    {
                        e++;
                    }

                    if (e > s)
                    {
                        keys.Add(t.Substring(s, e - s));
                    }
                }
                else
                {
                    Match m = SectionPattern.Match(t);
                    if (m.Success)
                    {
                        keys.Add(m.Groups[1].Value);
                    }
                }
            }

            return keys.ToArray();
        }
    }

    [HarmonyPatch(typeof(SceneGame), nameof(SceneGame.Awake))]
    internal static class TxLoadSceneAwakeHook
    {
        private static void Prefix()
        {
            TxLoadCommand.ResetForNewGame();
        }
    }

    [HarmonyPatch(typeof(TX), nameof(TX.reloadTx))]
    internal static class TxLoadReloadHook
    {
        private static void Postfix()
        {
            TxLoadCommand.ReapplyAll();
        }
    }
}
