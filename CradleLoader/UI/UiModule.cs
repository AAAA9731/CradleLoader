namespace CradleLoader.UI
{
    /// <summary>CUI：模组用 .cui 写的界面（由 CradleToolkit 生成代码）。</summary>
    internal static class UiModule
    {
        static bool initialized;

        internal static void Initialize()
        {
            if (initialized) return;
            initialized = true;

            CUIManager.Init();
        }
    }
}
