using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace CradleLoader.Errors
{
    /// <summary>
    /// 本局的错误记录：每类错误（来源模组 + 异常类型 + 上下文 + 抛出位置）一条，重复发生只计数，日志里只在第 1、10、100……次各写一笔。
    /// 致命错误另外登记，一条都不合并。标题画面的错误告知页与致命错误页从这里取数据。线程安全。
    /// </summary>
    internal static class ErrorLog
    {
        /// <summary>一类错误。</summary>
        internal sealed class Entry
        {
            internal Entry(string type, string culprit, string context)
            {
                Type = type;
                Culprit = culprit;
                Context = context;
            }

            /// <summary>异常类型短名，如 <c>NullReferenceException</c>。</summary>
            internal string Type { get; }

            /// <summary>来源模组的显示名；判不出来为 null。</summary>
            internal string Culprit { get; }

            /// <summary>上报时给的上下文；全局兜底抓到的没有，为 null。</summary>
            internal string Context { get; }

            /// <summary>累计次数。</summary>
            internal int Count { get; set; }
        }

        /// <summary>最多记多少类；再往后的新类别照常写日志，但不进告知页，防止异常风暴吃光内存。</summary>
        const int MaxEntries = 64;

        /// <summary>致命错误最多留几条完整记录，超出只计数。</summary>
        const int MaxFatals = 8;

        static readonly object gate = new();
        static readonly List<Entry> entries = [];
        static readonly Dictionary<string, Entry> byKey = new(StringComparer.Ordinal);
        static readonly List<FatalError> fatals = [];
        static int fatalCount;

        /// <summary>防重入：记录过程中自己打的日志、自己抛的异常不能绕回来再记一条。</summary>
        [ThreadStatic]
        static bool inside;

        /// <summary>本局已记的错误类别，按首次出现顺序。</summary>
        internal static Entry[] Entries
        {
            get
            {
                lock (gate)
                {
                    return entries.ToArray();
                }
            }
        }

        /// <summary>本局报出过的致命错误总数。</summary>
        internal static int FatalCount
        {
            get
            {
                lock (gate)
                {
                    return fatalCount;
                }
            }
        }

        /// <summary>第一条致命错误（告知页展示的那一条），后续往往是它的连锁反应。</summary>
        internal static FatalError FirstFatal
        {
            get
            {
                lock (gate)
                {
                    return fatals.Count > 0 ? fatals[0] : null;
                }
            }
        }

        /// <summary>
        /// 记一次异常。<paramref name="culprit"/> 为 null 时按堆栈找来源。
        /// <paramref name="alreadyLogged"/> 为真表示别的插件已经把它写进了日志，这里只记不写。
        /// </summary>
        internal static void Report(Exception exception, string context, Assembly culprit, bool alreadyLogged = false)
        {
            if (exception == null || inside)
            {
                return;
            }

            inside = true;
            try
            {
                string owner = Culprits.NameOf(culprit ?? Culprits.FromStack(exception));
                int count = Record(exception.GetType().Name, owner, context, ThrowSite(exception));
                if (alreadyLogged)
                {
                    return;
                }

                if (count == 1)
                {
                    Plugin.Logger.LogError($"[CradleLoader] {Describe(owner, context)}\n{exception}");
                }
                else if (IsMilestone(count))
                {
                    Plugin.Logger.LogError(
                        $"[CradleLoader] {Describe(owner, context)}: repeated {count} times ({exception.GetType().Name}: {exception.Message})");
                }
            }
            catch (Exception)
            {
                // 记录本身出错只能放弃，不能再往外抛。
            }
            finally
            {
                inside = false;
            }
        }

        /// <summary>
        /// Unity 日志通道抓到的异常，只有文本。异常正文 Unity 已经写进日志，这里只在堆栈里认得出插件代码时记一类、补一行来源；
        /// 认不出的是原版自己的错误，不记。
        /// </summary>
        internal static void ReportUnityException(string condition, string stackTrace)
        {
            if (inside || string.IsNullOrEmpty(condition))
            {
                return;
            }

            inside = true;
            try
            {
                Assembly assembly = Culprits.FromStackText(stackTrace);
                if (assembly == null)
                {
                    return;
                }

                string owner = Culprits.NameOf(assembly);
                int count = Record(TypeOf(condition), owner, null, FirstLine(stackTrace));
                if (count == 1)
                {
                    Plugin.Logger.LogError($"[CradleLoader] The exception above came from {owner}.");
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                inside = false;
            }
        }

        /// <summary>登记一条致命错误并写日志。</summary>
        internal static void Fatal(FatalError fatal)
        {
            if (fatal == null || inside)
            {
                return;
            }

            inside = true;
            try
            {
                lock (gate)
                {
                    fatalCount++;
                    if (fatals.Count < MaxFatals)
                    {
                        fatals.Add(fatal);
                    }
                }

                Plugin.Logger.LogError($"[CradleLoader] Fatal error (reported by {fatal.Source}): {fatal.Reason?.Neutral}");
                foreach (string detail in fatal.Details)
                {
                    Plugin.Logger.LogError($"[CradleLoader]   * {detail}");
                }

                foreach (Assembly assembly in fatal.Culprits)
                {
                    Plugin.Logger.LogError($"[CradleLoader]   responsible: {Culprits.NameOf(assembly) ?? assembly?.GetName().Name}");
                }

                Plugin.Logger.LogError("[CradleLoader] This session cannot continue: the title screen will block the menu and ask the player to quit.");
            }
            catch (Exception)
            {
                // 登记本身出错也不能往外抛；fatalCount 已经加过，告知页仍会拦住玩家。
            }
            finally
            {
                inside = false;
            }
        }

        /// <summary>同类就加一次计数并返回累计次数；新类别建一条，返回 1。</summary>
        static int Record(string type, string culprit, string context, string site)
        {
            string key = culprit + "|" + type + "|" + context + "|" + site;
            lock (gate)
            {
                if (byKey.TryGetValue(key, out Entry entry))
                {
                    return ++entry.Count;
                }

                if (entries.Count >= MaxEntries)
                {
                    return 1;
                }

                entry = new Entry(type, culprit, context) { Count = 1 };
                byKey.Add(key, entry);
                entries.Add(entry);
                return 1;
            }
        }

        static string Describe(string owner, string context)
        {
            string from = owner != null ? $"Error from {owner}" : "Error from an unknown source";
            return context != null ? $"{from} while {context}" : from;
        }

        static bool IsMilestone(int count)
        {
            for (int milestone = 10; milestone > 0 && milestone <= count; milestone *= 10)
            {
                if (count == milestone)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>最内层异常的抛出方法，用来区分同类型、同上下文但出自不同地方的错误。</summary>
        static string ThrowSite(Exception exception)
        {
            MethodBase method = new StackTrace(exception.GetBaseException(), false).GetFrame(0)?.GetMethod();
            return method == null ? null : method.DeclaringType?.FullName + "." + method.Name;
        }

        /// <summary>Unity 异常日志的第一行形如 <c>NullReferenceException: Object reference not set ...</c>，取冒号前的类型名。</summary>
        static string TypeOf(string condition)
        {
            int colon = condition.IndexOf(':');
            string type = colon > 0 ? condition.Substring(0, colon).Trim() : condition.Trim();
            int dot = type.LastIndexOf('.');
            return dot >= 0 ? type.Substring(dot + 1) : type;
        }

        static string FirstLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            int newline = text.IndexOf('\n');
            return (newline >= 0 ? text.Substring(0, newline) : text).Trim();
        }
    }
}
