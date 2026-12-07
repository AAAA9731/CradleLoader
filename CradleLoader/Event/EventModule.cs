namespace CradleLoader.Events
{
    /// <summary>Startup entry of the event command module, called by <c>Plugin.Start</c>.</summary>
    internal static class EventModule
    {
        internal static void Initialize()
        {
            EventCommandRegistry.ScanAll();
        }
    }
}
