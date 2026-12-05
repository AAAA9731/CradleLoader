namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// CradleLoader.Magic 的日志出口，文案用英文（中文在部分控制台编码下会乱码）。游戏内给玩家看的文字不走这里。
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
