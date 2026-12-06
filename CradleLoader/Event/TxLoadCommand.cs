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
    /// 内置命令 <c>TX_LOAD</c>：<c>TX_LOAD &lt;&lt;&lt;EOF [语言key]</c> 之后到 <c>EOF;</c> 为止的正文是 tx*.txt 格式，交给原版 <c>TX.readTexts</c>。
    /// 语言 key 省略或为 <c>*</c> 时写入全部语言。覆盖在游戏会话内有效，新游戏和读档时恢复原文。
    /// </summary>
    internal static class TxLoadCommand
    {
        private static readonly List<KeyValuePair<string, string>> Registry = new List<KeyValuePair<string, string>>();

        private static readonly Regex SectionPattern = new Regex(@"^/\*\s*_{3}\s*(\S+)", RegexOptions.Compiled);

        /// <summary>消费 heredoc 正文并应用。预读和运行各调用一次，正文都要读走。</summary>
        internal static void Handle(CsvReader r)
        {
            // 在读正文之前取位置，报的是 TX_LOAD 那一行。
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
            // 回放（ReapplyAll）按登记顺序进行，要和最后一次执行的顺序一致：同一正文再次执行时挪到末尾，
            // 不留在首次登记的位置，否则 A、B、A 之后重载会显示 B。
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

        /// <summary>进入游戏（新游戏或读档）时清掉所有覆盖，并让原版重读原文。</summary>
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
                // reloadTx(false) 按系统语言重选语言族，会丢掉玩家当前选的语言，重载后换回。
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

        /// <summary>原版 <c>TX.reloadTx</c> 之后重新套用全部覆盖。</summary>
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

                // readTexts 是追加写入，先清空对应条目，重复执行才不会叠加。
                for (int i = 0; i < keys.Length; i++)
                {
                    TX.getTX(keys[i], false, false, kv.Value).setContent("");
                }

                TX.readTexts(body, kv.Value);
                n++;
            }

            EventLog.Info("TX_LOAD: " + keys.Length + " key(s) -> " + n + " family(ies)" + ((fam != null) ? " [" + fam + "]" : ""));
        }

        // 正文里的 "&&key" 行和 "/* ___ key ___ */" 段头列出的键。
        private static string[] ExtractKeys(string body)
        {
            var keys = new List<string>();
            string[] lines = body.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith("&&", StringComparison.Ordinal))
                {
                    // 和原版 TX.readTexts 一样：&& 之后先跳过空白，再取到下一个空白为止的词，key 里可以有点号等字符。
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
