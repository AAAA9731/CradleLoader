using System;

namespace CradleLoader.Addons.Adapters
{
    internal static class AdapterSafe
    {
        /// <summary>
        /// Reads fields of vanilla objects: some reads throw while the text system or scene is not ready yet;
        /// in that case it falls back to a stable fallback value so the whole projection batch is not interrupted.
        /// </summary>
        internal static T Read<T>(Func<T> read, T fallback)
        {
            try
            {
                return read();
            }
            catch
            {
                return fallback;
            }
        }
    }
}
