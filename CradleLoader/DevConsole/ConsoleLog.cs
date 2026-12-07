using System;
using System.Collections.Generic;
using BepInEx.Logging;

namespace CradleLoader.DevConsole
{
    internal enum ConsoleLineKind
    {
        Normal,
        Input,
        Dim,
        Success,
        Warning,
        Error,
    }

    internal readonly struct ConsoleLine
    {
        internal ConsoleLine(string text, ConsoleLineKind kind)
        {
            Text = text;
            Kind = kind;
        }

        internal string Text { get; }

        internal ConsoleLineKind Kind { get; }
    }

    /// <summary>Levels of the "console shows log" setting.</summary>
    public enum ConsoleLogLevel
    {
        /// <summary>Does not forward BepInEx logs.</summary>
        Off,
        /// <summary>Forwards errors only (Error and Fatal).</summary>
        Errors,
        /// <summary>Forwards errors and warnings; the default.</summary>
        Warnings,
        /// <summary>Forwards all logs, including info.</summary>
        All,
    }

    /// <summary>
    /// Console output: command results plus BepInEx logs forwarded per the setting. Logs may come from other threads, so Add and Clear run under the <c>gate</c> lock.
    /// Keeps only the latest 2000 lines (<see cref="Capacity"/>).
    /// </summary>
    internal static class ConsoleLog
    {
        private const int Capacity = 2000;
        private const int MaxLineLength = 2000;

        private static readonly object gate = new object();
        private static readonly List<ConsoleLine> lines = new List<ConsoleLine>();
        // Lines trimmed since startup (trimmed from the front, added on Clear); absolute index = removed + list index.
        private static long removed;
        private static LogListener listener;

        // Startup buffer: before the console is first opened, recent Warning, Error and Fatal logs are stored here (stored, not shown) and poured in when it first opens.
        private const int StartupCapacity = 300;
        private const LogLevel StartupLevels = LogLevel.Warning | LogLevel.Error | LogLevel.Fatal;
        private static readonly object startupGate = new object();
        private static readonly Queue<StartupEntry> startupEntries = new Queue<StartupEntry>();
        private static StartupListener startupListener;

        /// <summary>Incremented on every Add and Clear; the UI uses it to tell whether there are new lines to lay out.</summary>
        internal static int Version { get; private set; }

        /// <summary>Current log level; Off by default.</summary>
        internal static ConsoleLogLevel Level { get; private set; }

        internal static void Add(string text, ConsoleLineKind kind)
        {
            lock (gate)
            {
                foreach (string line in (text ?? "null").Replace("\r\n", "\n").Split('\n'))
                {
                    // Very long lines break IMGUI layout, so truncate
                    string shown = line.Length > MaxLineLength
                        ? line.Substring(0, MaxLineLength) + " … (" + (line.Length - MaxLineLength) + " more characters)"
                        : line;
                    lines.Add(new ConsoleLine(shown, kind));
                }

                if (lines.Count > Capacity)
                {
                    int drop = lines.Count - Capacity;
                    lines.RemoveRange(0, drop);
                    removed += drop;
                }

                Version++;
            }
        }

        internal static void Clear()
        {
            lock (gate)
            {
                removed += lines.Count;
                lines.Clear();
                Version++;
            }
        }

        /// <summary>Absolute index of the next line (counted from startup; trimmed lines keep their numbers).</summary>
        internal static long NextIndex
        {
            get
            {
                lock (gate)
                {
                    return removed + lines.Count;
                }
            }
        }

        /// <summary>Lines with absolute index at least from; first is the index of the first remaining line, version is Version at read time.</summary>
        internal static ConsoleLine[] ReadFrom(long from, out long first, out int version)
        {
            lock (gate)
            {
                first = removed;
                version = Version;
                long start = Math.Max(from, removed);
                int offset = (int)(start - removed);
                return offset >= lines.Count ? Array.Empty<ConsoleLine>() : lines.GetRange(offset, lines.Count - offset).ToArray();
            }
        }

        internal static ConsoleLine[] Snapshot()
        {
            lock (gate)
            {
                return lines.ToArray();
            }
        }

        /// <summary>Attaches or detaches the BepInEx log listener according to the level.</summary>
        internal static void SetLogLevel(ConsoleLogLevel level)
        {
            Level = level;
            if (level == ConsoleLogLevel.Off)
            {
                if (listener != null)
                {
                    BepInEx.Logging.Logger.Listeners.Remove(listener);
                    listener = null;
                }

                return;
            }

            if (listener == null)
            {
                // Console opened for the first time: pour in the startup buffer first, then attach the real listener; later logs go straight to the console.
                ShowStartupEntries(level);
                listener = new LogListener();
                BepInEx.Logging.Logger.Listeners.Add(listener);
            }

            listener.Level = level;
        }

        /// <summary>
        /// Call once as early as possible at startup (in Plugin.Awake once Logger is available): until the console is opened, recent Warning, Error and Fatal logs go into a buffer that is added when the console first opens.
        /// </summary>
        internal static void StartBuffering()
        {
            StartupListener buffer;
            lock (startupGate)
            {
                if (startupListener != null)
                {
                    return;
                }

                buffer = new StartupListener();
                startupListener = buffer;
            }

            BepInEx.Logging.Logger.Listeners.Add(buffer);
        }

        /// <summary>
        /// Called when the console first opens (SetLogLevel changes from Off to another level): pours buffered logs the level covers into the console, preceded by a separator line, then detaches the buffer listener and clears the buffer.
        /// Does nothing when the buffer was already detached (opened before).
        /// </summary>
        private static void ShowStartupEntries(ConsoleLogLevel level)
        {
            StartupListener buffer;
            List<StartupEntry> entries;
            lock (startupGate)
            {
                buffer = startupListener;
                if (buffer == null)
                {
                    return;
                }

                // Null it first so later logs are no longer buffered
                startupListener = null;
                entries = new List<StartupEntry>(startupEntries);
                startupEntries.Clear();
            }

            // Listeners are not added or removed inside startupGate, to avoid waiting on BepInEx's internal lock while it dispatches logs.
            BepInEx.Logging.Logger.Listeners.Remove(buffer);

            bool headerShown = false;
            foreach (StartupEntry entry in entries)
            {
                if (!TryClassify(entry.Level, level, out ConsoleLineKind kind))
                {
                    continue;
                }

                if (!headerShown)
                {
                    Add("--- Warnings and errors logged before the console was enabled ---", ConsoleLineKind.Dim);
                    headerShown = true;
                }

                Add("[" + entry.Source + "] " + entry.Text, kind);
            }
        }

        /// <summary>Decides the console line kind from the log level and setting; returns false when the setting hides this level.</summary>
        private static bool TryClassify(LogLevel logLevel, ConsoleLogLevel current, out ConsoleLineKind kind)
        {
            if ((logLevel & (LogLevel.Error | LogLevel.Fatal)) != 0)
            {
                kind = ConsoleLineKind.Error;
                return true;
            }

            if ((logLevel & LogLevel.Warning) != 0)
            {
                kind = ConsoleLineKind.Warning;
                return current >= ConsoleLogLevel.Warnings;
            }

            kind = ConsoleLineKind.Dim;
            return current >= ConsoleLogLevel.All;
        }

        /// <summary>One log in the startup buffer: level, source name, text.</summary>
        private readonly struct StartupEntry
        {
            internal StartupEntry(LogLevel level, string source, string text)
            {
                Level = level;
                Source = source;
                Text = text;
            }

            internal LogLevel Level { get; }

            internal string Source { get; }

            internal string Text { get; }
        }

        /// <summary>Listener while the console is not open: only stores Warning, Error and Fatal in the buffer, without showing or logging them (logging would come back here).</summary>
        private sealed class StartupListener : ILogListener
        {
            public LogLevel LogLevelFilter => StartupLevels;

            public void LogEvent(object sender, LogEventArgs args)
            {
                if (args == null || (args.Level & StartupLevels) == 0)
                {
                    return;
                }

                string source = args.Source?.SourceName ?? "?";
                string text = Convert.ToString(args.Data);
                lock (startupGate)
                {
                    // Buffer already detached (console was opened): store nothing more
                    if (startupListener != this)
                    {
                        return;
                    }

                    startupEntries.Enqueue(new StartupEntry(args.Level, source, text));
                    while (startupEntries.Count > StartupCapacity)
                    {
                        startupEntries.Dequeue();
                    }
                }
            }

            public void Dispose() { }
        }

        private sealed class LogListener : ILogListener
        {
            internal ConsoleLogLevel Level = ConsoleLogLevel.Warnings;

            public LogLevel LogLevelFilter => LogLevel.All;

            public void LogEvent(object sender, LogEventArgs args)
            {
                if (args == null)
                {
                    return;
                }

                if (!TryClassify(args.Level, Level, out ConsoleLineKind kind))
                {
                    return;
                }

                string source = args.Source?.SourceName ?? "?";
                Add("[" + source + "] " + Convert.ToString(args.Data), kind);
            }

            public void Dispose() { }
        }
    }
}
