using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace CradleLoader.Errors
{
    /// <summary>
    /// 本局的错误记录：每类错误一条，重复发生只计数，日志里只在第 1、10、100……次各写一笔。
    /// 异常按"异常类型 + 上下文 + 抛出位置"分类；内容错误（<see cref="ReportContent"/>）按"所属模组 + 消息"分类。
    /// 标题画面的错误告知页和控制台 <c>errors</c> 从这里取数据。线程安全。
    /// </summary>
    internal static class ErrorLog
    {
        /// <summary>一类错误。</summary>
        internal sealed class Entry
        {
            internal Entry(string type, string context, string message, string site, string owner)
            {
                Type = type;
                Context = context;
                Message = message;
                Site = site;
                Owner = owner;
            }

            /// <summary>异常类型短名，如 <c>NullReferenceException</c>；内容错误为 <see cref="ContentType"/>。</summary>
            internal string Type { get; }

            /// <summary>上报时给的上下文；全局兜底抓到的和内容错误没有，为 null。</summary>
            internal string Context { get; }

            /// <summary>第一次发生时的异常消息；内容错误就是那条消息。</summary>
            internal string Message { get; }

            /// <summary>最内层异常的抛出方法（<c>类型.方法</c>）；内容错误和取不到时为 null。</summary>
            internal string Site { get; }

            /// <summary>所属模组的名字（模组包名或插件名）；判断不出来时为 null。</summary>
            internal string Owner { get; }

            /// <summary>累计次数。</summary>
            internal int Count { get; set; }
        }

        /// <summary>内容错误的 <see cref="Entry.Type"/>。</summary>
        internal const string ContentType = "Content";

        /// <summary>告知页和 <c>errors</c> 最多列多少类；之后的新类别照常去重、计数、写日志，只是不列出来。</summary>
        const int MaxEntries = 64;

        /// <summary>去重表最多记多少类，防止异常风暴吃光内存；超过以后的新类别不再去重，每次只写一行不带堆栈的日志。</summary>
        const int MaxTracked = 4096;

        static readonly object gate = new();
        static readonly List<Entry> entries = [];
        static readonly Dictionary<string, Entry> byKey = new(StringComparer.Ordinal);
        static int unlisted;

        /// <summary>防重入：记录过程中自己打的日志、自己抛的异常不能绕回来再记一条。</summary>
        [ThreadStatic]
        static bool inside;

        /// <summary>本局已记、要列出来的错误类别，按首次出现顺序，最多 <see cref="MaxEntries"/> 类。</summary>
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

        /// <summary>记下了但因为超过 <see cref="MaxEntries"/> 没列出来的类别数。</summary>
        internal static int Unlisted
        {
            get
            {
                lock (gate)
                {
                    return unlisted;
                }
            }
        }

        /// <summary>
        /// 记一次异常。<paramref name="alreadyLogged"/> 为真表示别的插件已经把它写进了日志，这里只记不写。
        /// <paramref name="owner"/> 是已知的所属模组名；为 null 时从调用栈里找第一个属于模组的方法。
        /// </summary>
        internal static void Report(Exception exception, string context, bool alreadyLogged = false, string owner = null)
        {
            if (exception == null || inside)
            {
                return;
            }

            inside = true;
            try
            {
                string type = exception.GetType().Name;
                string site = ThrowSite(exception);
                Entry entry = Record(type + "|" + context + "|" + site, type, context, exception.Message, site, owner, exception, out int count);
                if (alreadyLogged)
                {
                    return;
                }

                string head = "[CradleLoader] " + OwnerTag(entry?.Owner ?? owner) + Describe(context);
                if (count == 1)
                {
                    Plugin.Logger.LogError($"{head}\n{exception}");
                }
                else if (count == Untracked)
                {
                    Plugin.Logger.LogError($"{head}: {type}: {exception.Message}");
                }
                else if (IsMilestone(count))
                {
                    Plugin.Logger.LogError($"{head}: repeated {count} times ({type}: {exception.Message})");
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
        /// 记一条内容错误：加载器读模组内容（地图、资源、设置声明、事件命令登记……）时发现、要作者改内容才能好的问题，没有异常对象。
        /// <paramref name="message"/> 原样写进日志（第 1、10、100……次），同一模组的同一条消息只算一类。
        /// <paramref name="owner"/> 是所属模组名（或程序集名），不知道时传 null。
        /// </summary>
        internal static void ReportContent(string owner, string message)
        {
            if (string.IsNullOrEmpty(message) || inside)
            {
                return;
            }

            inside = true;
            try
            {
                Record(ContentType + "|" + owner + "|" + message, ContentType, null, message, null, owner, null, out int count);
                if (count == 1 || count == Untracked)
                {
                    Plugin.Logger.LogError(message);
                }
                else if (IsMilestone(count))
                {
                    Plugin.Logger.LogError($"{message} (repeated {count} times)");
                }
            }
            catch (Exception)
            {
                // 同 Report。
            }
            finally
            {
                inside = false;
            }
        }

        /// <summary><see cref="Record"/> 的计数结果：去重表满了，这一类没有记下。</summary>
        const int Untracked = -1;

        /// <summary>
        /// 同类就加一次计数；新类别建一条（所属模组在这里才去算，重复发生的不再翻调用栈）。
        /// 返回这一类的记录，<paramref name="count"/> 是累计次数；去重表满了时返回 null，次数为 <see cref="Untracked"/>。
        /// </summary>
        static Entry Record(string key, string type, string context, string message, string site, string owner, Exception exception, out int count)
        {
            lock (gate)
            {
                if (byKey.TryGetValue(key, out Entry known))
                {
                    count = ++known.Count;
                    return known;
                }

                if (byKey.Count >= MaxTracked)
                {
                    count = Untracked;
                    return null;
                }
            }

            owner ??= OwnerOf(exception);
            lock (gate)
            {
                // 锁外算归属期间别的线程可能已经建了同一类。
                if (byKey.TryGetValue(key, out Entry known))
                {
                    count = ++known.Count;
                    return known;
                }

                var entry = new Entry(type, context, message, site, owner) { Count = 1 };
                byKey.Add(key, entry);
                if (entries.Count < MaxEntries)
                {
                    entries.Add(entry);
                }
                else
                {
                    unlisted++;
                }

                count = 1;
                return entry;
            }
        }

        static string Describe(string context)
            => context != null ? $"Error while {context}" : "Error";

        static string OwnerTag(string owner)
            => owner != null ? "[" + owner + "] " : "";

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

        /// <summary>
        /// 异常属于哪个模组：从最内层异常起，沿调用栈找第一个属于模组（不是 CradleLoader 自己）的方法。
        /// 只在新类别第一次出现时调用。找不到或出错时为 null。
        /// </summary>
        static string OwnerOf(Exception exception)
        {
            if (exception == null)
            {
                return null;
            }

            try
            {
                Assembly self = typeof(ErrorLog).Assembly;
                for (Exception current = exception.GetBaseException(); current != null; current = ReferenceEquals(current, exception) ? null : exception)
                {
                    StackFrame[] frames = new StackTrace(current, false).GetFrames();
                    if (frames == null)
                    {
                        continue;
                    }

                    foreach (StackFrame frame in frames)
                    {
                        Assembly assembly = frame.GetMethod()?.DeclaringType?.Assembly;
                        if (assembly == null || assembly == self)
                        {
                            continue;
                        }

                        string name = Loader.ModulesAPI.ModNameOf(assembly);
                        if (name != null)
                        {
                            return name;
                        }
                    }
                }
            }
            catch (Exception)
            {
                // 归属只是附加信息，取不到就算了。
            }

            return null;
        }
    }
}
