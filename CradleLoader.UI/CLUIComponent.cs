using CradleLoader.Components;

namespace CradleLoader.UI
{
    public sealed class CLUIComponent : CLComponent
    {
        public override string Id => "CradleLoader.UI";

        public override int Order => 300;

        public override void Start()
        {
            // 必须先占住标题菜单入口，再扫描设置项，最后启动 PUI 运行时。
            CLManagementUI.RegisterButton();
            Settings.SettingsAttributeScanner.ScanAll();
            PUIManager.Init();
        }
    }
}
