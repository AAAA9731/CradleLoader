using CradleLoader.Loader;

namespace CradleLoader.UI
{
    /// <summary>模组管理入口按钮与 CUI。</summary>
    internal static class UiModule
    {
        static bool initialized;

        internal static void Initialize()
        {
            if (initialized) return;
            initialized = true;

            CLManagementUI.RegisterButton();
            CUIManager.Init();
        }
    }
}
