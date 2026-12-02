using CradleLoader.Components;

namespace CradleLoader.UI
{
    public sealed class CLUIComponent : CLComponent
    {
        public override string Id => "CradleLoader.UI";

        public override int Order => 300;

        public override void Start()
        {
            // 先占住标题菜单入口，再启动 PUI 运行时。设置项扫描是核心的事，在全部组件 Start 之后由 Plugin.Start 做。
            CLManagementUI.RegisterButton();
            PUIManager.Init();
        }
    }
}
