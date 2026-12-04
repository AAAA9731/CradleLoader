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
        Off,
        Errors,
        Warnings,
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
                listener = new LogListener();
                BepInEx.Logging.Logger.Listeners.Add(listener);
            }

            listener.Level = level;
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

                ConsoleLineKind kind;
                if ((args.Level & (LogLevel.Error | LogLevel.Fatal)) != 0)
                {
                    kind = ConsoleLineKind.Error;
                }
                else if ((args.Level & LogLevel.Warning) != 0)
                {
                    if (Level < ConsoleLogLevel.Warnings)
                    {
                        return;
                    }

                    kind = ConsoleLineKind.Warning;
                }
                else
                {
                    if (Level < ConsoleLogLevel.All)
                    {
                        return;
                    }

                    kind = ConsoleLineKind.Dim;
                }

                string source = args.Source?.SourceName ?? "?";
                Add("[" + source + "] " + Convert.ToString(args.Data), kind);
            }

            public void Dispose() { }
        }
    }
}
