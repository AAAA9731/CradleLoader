namespace CradleLoader.Lang
{
    /// <summary>.plang 文本：扫描模组的文本表，文案登记进 <see cref="CLAPI.Localization"/> 的文案表。</summary>
    internal static class LangModule
    {
        static bool initialized;

        internal static void Initialize()
        {
            if (initialized) return;
            initialized = true;

            PlangRegistryScanner.ScanAll();
        }
    }
}
