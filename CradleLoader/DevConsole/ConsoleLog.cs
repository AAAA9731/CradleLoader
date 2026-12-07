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

    /// <summary>设置里"控制台显示日志"的档位。</summary>
    public enum ConsoleLogLevel
    {
        /// <summary>不转发 BepInEx 日志。</summary>
        Off,
        /// <summary>只转发错误日志（Error 和 Fatal）。</summary>
        Errors,
        /// <summary>转发错误和警告，默认是这一档。</summary>
        Warnings,
        /// <summary>转发全部日志，包括普通信息。</summary>
        All,
    }

    /// <summary>
    /// 控制台的输出：命令结果，加上按设置转过来的 BepInEx 日志。日志可能来自别的线程，Add 和 Clear 在 <c>gate</c> 锁里做。
    /// 只保留最近 2000 行（<see cref="Capacity"/>）。
    /// </summary>
    internal static class ConsoleLog
    {
        private const int Capacity = 2000;
        private const int MaxLineLength = 2000;

        private static readonly object gate = new object();
        private static readonly List<ConsoleLine> lines = new List<ConsoleLine>();
        // 从启动起被裁掉的行数（裁前面、Clear 时加上），绝对序号 = removed + 下标。
        private static long removed;
        private static LogListener listener;

        // 启动缓冲：控制台还没开时，最近的 Warning、Error、Fatal 日志存在这里（只存不显示），控制台第一次开时灌进去。
        private const int StartupCapacity = 300;
        private const LogLevel StartupLevels = LogLevel.Warning | LogLevel.Error | LogLevel.Fatal;
        private static readonly object startupGate = new object();
        private static readonly Queue<StartupEntry> startupEntries = new Queue<StartupEntry>();
        private static StartupListener startupListener;

        /// <summary>每次 Add、Clear 都加一，界面据此判断有没有新行要排版。</summary>
        internal static int Version { get; private set; }

        /// <summary>当前生效的日志档位，默认 Off。</summary>
        internal static ConsoleLogLevel Level { get; private set; }

        internal static void Add(string text, ConsoleLineKind kind)
        {
            lock (gate)
            {
                foreach (string line in (text ?? "null").Replace("\r\n", "\n").Split('\n'))
                {
                    // 超长的行会让 IMGUI 排版失败，截断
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

        /// <summary>下一行的绝对序号（从启动算，被裁掉的行也占号）。</summary>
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

        /// <summary>绝对序号不小于 from 的行；first 是现存第一行的序号，version 是读的时候的 Version。</summary>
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

        /// <summary>按档位挂上或摘下 BepInEx 日志监听。</summary>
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
                // 控制台第一次开：先把启动缓冲灌进来，再挂正式监听，之后的日志直接进控制台。
                ShowStartupEntries(level);
                listener = new LogListener();
                BepInEx.Logging.Logger.Listeners.Add(listener);
            }

            listener.Level = level;
        }

        /// <summary>
        /// 启动时尽早调一次（Plugin.Awake 里 Logger 可用之后）：控制台没开之前，最近的 Warning、Error、Fatal 存进缓冲，控制台第一次开时补进去。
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
        /// 控制台第一次开时调用（SetLogLevel 从 Off 变成别的档位）：把缓冲里档位够得着的日志灌进控制台，前面加一行分隔；然后摘掉缓冲监听、清空缓冲。
        /// 缓冲已经摘过（之前开过）就什么都不做。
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

                // 先置空，之后到来的日志不再存进缓冲
                startupListener = null;
                entries = new List<StartupEntry>(startupEntries);
                startupEntries.Clear();
            }

            // 监听的增删不放在 startupGate 里做，免得和 BepInEx 分发日志时的内部锁互相等待。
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

        /// <summary>按日志级别和档位决定控制台行的类别；档位不显示这一级时返回 false。</summary>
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

        /// <summary>启动缓冲里的一条日志：级别、来源名、文字。</summary>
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

        /// <summary>控制台没开时的监听：只把 Warning、Error、Fatal 存进缓冲，不显示，也不写日志（写日志会回到这里）。</summary>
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
                    // 缓冲已经摘掉（控制台开过）的，不再存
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
