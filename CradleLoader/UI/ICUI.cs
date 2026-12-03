using nel;

namespace CradleLoader.UI
{
    public interface ICUI
    {
        string Name { get; }

        UiBoxDesigner GetUIWindow(UiBoxDesignerFamily source);

        void BuildUI(UiBoxDesigner designer);
    }
}
