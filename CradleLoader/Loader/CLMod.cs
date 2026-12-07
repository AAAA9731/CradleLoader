using BepInEx.Unity.Mono;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Loader
{
    /// <summary>
    /// Base class of the code entry class in a mod package. The entry class is optional, at most one per package; do not add <c>[BepInPlugin]</c>:
    /// the preloader generates a plugin class inheriting it from About.xml, which BepInEx loads as usual, so it is used like <c>BaseUnityPlugin</c> (Awake, Update, Logger, Config).
    /// Entry class requirements: public, not sealed, with a public or protected parameterless constructor.
    /// </summary>
    public abstract class CLMod : BaseUnityPlugin
    {
        /// <summary>The mod package this plugin belongs to; available already in Awake.</summary>
        public ModPackage Package => ModPackageRegistry.Find(Info.Metadata.GUID);

        /// <summary>Called once after CradleLoader's modules are initialized and all mod content is registered; settings and <c>CLAPI.Save</c> are ready by then.</summary>
        protected virtual void OnDataLoaded() { }

        internal void InvokeDataLoaded() => OnDataLoaded();
    }
}
