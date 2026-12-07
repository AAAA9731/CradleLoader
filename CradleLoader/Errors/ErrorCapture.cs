using System;
using BepInEx.Logging;

namespace CradleLoader.Errors
{
    /// <summary>
    /// Global catch-all: picks up exceptions from the AppDomain and BepInEx log channels and hands them to <see cref="ErrorLog"/>.
    /// The Unity log channel is not captured: the game's own exceptions are mixed with mods' there and cannot be told apart without ownership checks; they still appear in Unity's log.
    /// </summary>
    internal static class ErrorCapture
    {
        /// <summary>Source name BepInEx uses when forwarding Unity logs; filtered out so entries are not recorded twice alongside the Unity log callback.</summary>
        const string UnitySourceName = "Unity Log";

        static CLLogListener listener;

        /// <summary>Called once by <c>Plugin.Awake</c>.</summary>
        internal static void Install()
        {
            // Each step has its own try: the two channels are independent, and failing to hook one should not affect the other.
            Try(() => AppDomain.CurrentDomain.UnhandledException += OnUnhandled);
            Try(() =>
            {
                listener = new CLLogListener();
                BepInEx.Logging.Logger.Listeners.Add(listener);
            });
        }

        // ================== AppDomain unhandled exceptions ==================

        /// <summary>Unhandled exceptions on background threads.</summary>
        static void OnUnhandled(object sender, UnhandledExceptionEventArgs args)
        {
            if (args.ExceptionObject is Exception exception)
            {
                ErrorLog.Report(exception, "running on a background thread (unhandled)");
            }
        }

        // ================== BepInEx log listener ==================

        /// <summary>
        /// Listens to the BepInEx log: <c>SourceName</c> gives the plugin name directly. Records only <c>Fatal</c> and <c>Error</c> entries carrying an
        /// <see cref="Exception"/> object; plain <c>LogError</c> is not recorded.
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

                // Unity logs are already collected through another channel; skip to avoid duplicates.
                if (source == UnitySourceName)
                {
                    return;
                }

                // Ignore the loader's own log: recording an error itself writes LogError.
                if (source == MyPluginInfo.PLUGIN_NAME)
                {
                    return;
                }

                bool fatal = (args.Level & LogLevel.Fatal) != 0;
                var exception = args.Data as Exception;

                if (exception != null)
                {
                    ErrorLog.Report(exception, $"logged by {source}", alreadyLogged: true, owner: source);
                    return;
                }

                if (fatal)
                {
                    ErrorLog.Report(
                        new PluginReportedError(Convert.ToString(args.Data)),
                        $"logged as fatal by {source}",
                        alreadyLogged: true,
                        owner: source);
                }
            }

            public void Dispose() { }
        }

        /// <summary>Wraps an error a plugin reports with <c>LogFatal</c> without an exception object, so downstream code handles it the same way.</summary>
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
