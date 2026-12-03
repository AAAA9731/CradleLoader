namespace CradleLoader.Res
{
    /// <summary>模组资源加载。</summary>
    internal static class ResModule
    {
        static bool initialized;

        internal static void Initialize()
        {
            if (initialized) return;
            initialized = true;

            ResStrings.Register();
            Runtime.ResRuntime.Init();
        }
    }
}
