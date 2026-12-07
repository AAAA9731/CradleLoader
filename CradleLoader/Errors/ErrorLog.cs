using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace CradleLoader.Errors
{
    /// <summary>
    /// Errors recorded this session: one entry per kind of error; repeats are only counted, and the log gets a line only on the 1st, 10th, 100th... occurrence.
    /// Exceptions are grouped by "exception type + context + throw site"; content errors (<see cref="ReportContent"/>) by "owning mod + message".
    /// The title screen's error notice page and the console command <c>errors</c> read from here. Thread-safe.
    /// </summary>
    internal static class ErrorLog
    {
        /// <summary>One kind of error.</summary>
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

            /// <summary>Short exception type name, such as <c>NullReferenceException</c>; <see cref="ContentType"/> for content errors.</summary>
            internal string Type { get; }

            /// <summary>Context given when reporting; null for errors caught by the global catch-all and for content errors.</summary>
            internal string Context { get; }

            /// <summary>Exception message from the first occurrence; for content errors, the message itself.</summary>
            internal string Message { get; }

            /// <summary>Method that threw the innermost exception (<c>Type.Method</c>); null for content errors or when unavailable.</summary>
            internal string Site { get; }

            /// <summary>Name of the owning mod (mod package name or plugin name); null when it cannot be determined.</summary>
            internal string Owner { get; }

            /// <summary>Total count.</summary>
            internal int Count { get; set; }
        }

        /// <summary><see cref="Entry.Type"/> of content errors.</summary>
        internal const string ContentType = "Content";

        /// <summary>Most kinds the notice page and <c>errors</c> list; new kinds after that are still deduplicated, counted and logged, just not listed.</summary>
        const int MaxEntries = 64;

        /// <summary>Most kinds the dedup table holds, so an exception storm cannot exhaust memory; new kinds beyond that are not deduplicated and each occurrence logs one line without a stack trace.</summary>
        const int MaxTracked = 4096;

        static readonly object gate = new();
        static readonly List<Entry> entries = [];
        static readonly Dictionary<string, Entry> byKey = new(StringComparer.Ordinal);
        static int unlisted;

        /// <summary>Reentrancy guard: logs written and exceptions thrown while recording must not loop back and be recorded again.</summary>
        [ThreadStatic]
        static bool inside;

        /// <summary>Error kinds recorded this session that are listed, in order of first occurrence, at most <see cref="MaxEntries"/>.</summary>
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

        /// <summary>Number of kinds recorded but not listed because they exceeded <see cref="MaxEntries"/>.</summary>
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
        /// Records one exception. When <paramref name="alreadyLogged"/> is true another plugin already wrote it to the log, so it is recorded but not written.
        /// <paramref name="owner"/> is the known owning mod name; when null, the first method on the call stack that belongs to a mod is used.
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
                // If recording itself fails, give up; never throw further.
            }
            finally
            {
                inside = false;
            }
        }

        /// <summary>
        /// Records a content error: a problem the loader finds while reading mod content (maps, resources, setting declarations, event command registrations...) that the author must fix; there is no exception object.
        /// <paramref name="message"/> is written to the log as is (on the 1st, 10th, 100th... occurrence); the same message from the same mod counts as one kind.
        /// <paramref name="owner"/> is the owning mod name (or assembly name); pass null if unknown.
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
                // Same as Report.
            }
            finally
            {
                inside = false;
            }
        }

        /// <summary>Count result of <see cref="Record"/>: the dedup table is full and this kind was not recorded.</summary>
        const int Untracked = -1;

        /// <summary>
        /// Increments the count for a known kind; creates an entry for a new kind (the owning mod is computed only here, so repeats do not walk the call stack again).
        /// Returns the entry for this kind with the total in <paramref name="count"/>; when the dedup table is full, returns null and the count is <see cref="Untracked"/>.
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
                // Another thread may have created the same kind while ownership was computed outside the lock.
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

        /// <summary>Method that threw the innermost exception; distinguishes errors of the same type and context that come from different places.</summary>
        static string ThrowSite(Exception exception)
        {
            MethodBase method = new StackTrace(exception.GetBaseException(), false).GetFrame(0)?.GetMethod();
            return method == null ? null : method.DeclaringType?.FullName + "." + method.Name;
        }

        /// <summary>
        /// Which mod an exception belongs to: starting from the innermost exception, finds the first method on the call stack that belongs to a mod (not CradleLoader itself).
        /// Called only when a new kind first occurs. Null when not found or on error.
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
                // Ownership is extra information; give up if it cannot be determined.
            }

            return null;
        }
    }
}
