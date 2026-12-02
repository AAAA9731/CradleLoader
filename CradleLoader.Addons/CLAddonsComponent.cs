using CradleLoader.Components;

namespace CradleLoader.Addons
{
    /// <summary>自定义物品、插件与技能扩展的组件边界。</summary>
    public sealed class CLAddonsComponent : CLComponent
    {
        public override string Id => "CradleLoader.Addons";
        public override int Order => 400;

        public override void Bootstrap() => AddonRuntime.RegisterPersistence();

        public override void Start()
        {
            AddonRuntime.Initialize(CLAPI.Modules.ModuleAssemblies);
        }

        public override void Shutdown() => AddonRuntime.Shutdown();
    }
}
