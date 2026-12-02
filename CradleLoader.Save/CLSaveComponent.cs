using CradleLoader.Components;

namespace CradleLoader.Save
{
    /// <summary>模组存档能力的组件入口。</summary>
    public sealed class CLSaveComponent : CLComponent
    {
        public override string Id => "CradleLoader.Save";
        public override int Order => 700;
    }
}
