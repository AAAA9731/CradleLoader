namespace CradleLoader.Events
{
    /// <summary>Log for built-in commands. Preread and run each execute once; the same message repeated consecutively is logged once.</summary>
    internal static class EventLog
    {
        private const string Tag = "[CradleLoader.Events] ";

        private static string last;

        internal static void Info(string message)
        {
            if (!Repeated("I", message))
            {
                Plugin.Logger.LogInfo(Tag + message);
            }
        }

        internal static void Warn(string message)
        {
            if (!Repeated("W", message))
            {
                Plugin.Logger.LogWarning(Tag + message);
            }
        }

        internal static void Error(string message)
        {
            if (!Repeated("E", message))
            {
                Plugin.Logger.LogError(Tag + message);
            }
        }

        private static bool Repeated(string kind, string message)
        {
            string key = kind + message;
            if (key == last)
            {
                return true;
            }

            last = key;
            return false;
        }
    }
}
