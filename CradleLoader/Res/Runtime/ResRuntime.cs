namespace CradleLoader.Res.Runtime
{
    /// <summary>素材系统的初始化，由 <c>Plugin.Start()</c> 调用（此时全部插件已 Awake）。</summary>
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

            // 借用原版资源不用挂载目录，单独扫一遍。
            GameResourceBinder.BindAll();

            Plugin.Logger.LogInfo("[CradleLoader.Res] Resource runtime initialized.");
        }
    }
}
