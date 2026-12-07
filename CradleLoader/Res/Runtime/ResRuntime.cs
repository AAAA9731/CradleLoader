namespace CradleLoader.Res.Runtime
{
    /// <summary>Initializes the resource system; called from <c>Plugin.Start()</c> (all plugins have run Awake by then).</summary>
    internal static class ResRuntime
    {
        private static bool initialized;

        internal static void Init()
        {
            if (initialized)
            {
                Plugin.Logger.LogWarning("[CradleLoader.Res] ResRuntime.Init was called more than once; ignored.");
                return;
            }

            initialized = true;
            ResHost.EnsureCreated();
            AutoBindScanner.ScanAll();

            // Borrowing game resources needs no mount folder; scan separately.
            GameResourceBinder.BindAll();

            Plugin.Logger.LogInfo("[CradleLoader.Res] Resource runtime initialized.");
        }
    }
}
