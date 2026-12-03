namespace CradleLoader.Lang
{
    /// <summary>.plang 文本：扫描模组的文本表并接入本地化查询。</summary>
    internal static class LangModule
    {
        static bool initialized;

        internal static void Initialize()
        {
            if (initialized) return;
            initialized = true;

            PlangRegistryScanner.ScanAll();
            CLAPI.Localization.RegisterResolver(PlangRuntime.Get);
        }
    }
}
