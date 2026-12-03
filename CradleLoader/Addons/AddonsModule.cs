namespace CradleLoader.Addons
{
    /// <summary>自定义物品、插件与技能扩展：扫描模组声明并建目录。</summary>
    internal static class AddonsModule
    {
        /// <summary>重复调用无副作用（目录建好后直接返回）。</summary>
        internal static void Initialize() => AddonRuntime.Initialize(CLAPI.Modules.PluginAssemblies);

        internal static void Shutdown() => AddonRuntime.Shutdown();
    }
}
