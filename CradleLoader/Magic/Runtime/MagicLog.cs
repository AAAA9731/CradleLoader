namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// Log output of CradleLoader.Magic; messages are in English (Chinese garbles under some console encodings). Text shown to players in game does not go through here.
    /// </summary>
    internal static class MagicLog
    {
        private const string Prefix = "[CradleLoader.Magic] ";

        internal static void Info(string message) => Plugin.Logger.LogMessage(Prefix + message);

        internal static void Debug(string message) => Plugin.Logger.LogInfo(Prefix + message);

        internal static void Warn(string message) => Plugin.Logger.LogWarning(Prefix + message);

        internal static void Error(string message) => Plugin.Logger.LogError(Prefix + message);
    }
}
