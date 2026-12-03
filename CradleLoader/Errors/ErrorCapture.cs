using System;
using BepInEx.Logging;

namespace CradleLoader.Errors
{
    /// <summary>
    /// 全局兜底：接住 AppDomain 与 BepInEx 日志两条通道里的异常，交给 <see cref="ErrorLog"/> 记录。
    /// 不收 Unity 日志通道：那里原版自己的异常和模组的混在一起，不判断归属就分不开，它们照样在 Unity 写的日志里。
    /// </summary>
    internal static class ErrorCapture
    {
        /// <summary>BepInEx 转发 Unity 日志时用的 source 名；须过滤掉，避免与 Unity 日志回调重复收录。</summary>
        const string UnitySourceName = "Unity Log";

        static bool installed;
        static CLLogListener listener;

        internal static void Install()
        {
            if (installed)
            {
                return;
            }

            installed = true;

            // 每一步单独 try：两条通道互不依赖，一条挂不上不该连累另一条。
            Try(() => AppDomain.CurrentDomain.UnhandledException += OnUnhandled);
            Try(() =>
            {
                listener = new CLLogListener();
                BepInEx.Logging.Logger.Listeners.Add(listener);
            });
        }

        // ================== AppDomain 未捕获异常 ==================

        /// <summary>后台线程未捕获异常。</summary>
        static void OnUnhandled(object sender, UnhandledExceptionEventArgs args)
        {
            if (args.ExceptionObject is Exception exception)
            {
                ErrorLog.Report(exception, "running on a background thread (unhandled)");
            }
        }

        // ================== BepInEx 日志监听 ==================

        /// <summary>
        /// 监听 BepInEx 日志：<c>SourceName</c> 直接给出插件名。只记 <c>Fatal</c> 和带
        /// <see cref="Exception"/> 对象的 <c>Error</c>，普通 <c>LogError</c> 不记。
        /// </summary>
        sealed class CLLogListener : ILogListener
        {
            public LogLevel LogLevelFilter => LogLevel.Error | LogLevel.Fatal;

            public void LogEvent(object sender, LogEventArgs args)
            {
                string source = args?.Source?.SourceName;
                if (source == null)
                {
                    return;
                }

                // Unity 日志已经从别的通道收过，跳过避免重复。
                if (source == UnitySourceName)
                {
                    return;
                }

                // 自己写的日志不听：错误记录本身就会写 LogError。
                if (source == MyPluginInfo.PLUGIN_NAME)
                {
                    return;
                }

                bool fatal = (args.Level & LogLevel.Fatal) != 0;
                var exception = args.Data as Exception;

                if (exception != null)
                {
                    ErrorLog.Report(exception, $"logged by {source}", alreadyLogged: true);
                    return;
                }

                if (fatal)
                {
                    ErrorLog.Report(
                        new PluginReportedError(Convert.ToString(args.Data)),
                        $"logged as fatal by {source}",
                        alreadyLogged: true);
                }
            }

            public void Dispose() { }
        }

        /// <summary>包装插件用 <c>LogFatal</c> 报出的无异常对象错误，让下游按统一路径处理。</summary>
        sealed class PluginReportedError : Exception
        {
            internal PluginReportedError(string message) : base(message) { }
        }

        static void Try(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] Failed to install an error capture channel; errors on that path will not be seen this session: {ex.Message}");
            }
        }
    }
}
