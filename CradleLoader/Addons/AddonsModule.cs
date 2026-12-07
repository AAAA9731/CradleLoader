namespace CradleLoader.Addons
{
    /// <summary>Custom items, plugins and skills: scans mod declarations and builds the catalog.</summary>
    internal static class AddonsModule
    {
        /// <summary>Calling it again has no side effect (returns immediately once the catalog is built).</summary>
        internal static void Initialize() => AddonRuntime.Initialize(CLAPI.Modules.PluginAssemblies);
    }
}
