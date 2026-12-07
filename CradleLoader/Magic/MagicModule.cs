using CradleLoader.Magic.Game;
using CradleLoader.Magic.Runtime;

namespace CradleLoader.Magic
{
    /// <summary>Startup entry of custom magic: discovers mod magic definitions, injects MKind entries, and drives the cancellation pump every frame.</summary>
    internal static class MagicModule
    {
        static bool initialized;

        internal static void Initialize()
        {
            if (initialized) return;
            initialized = true;

            MagicRuntimeHost.Initialize();
            CLAPI.Errors.Guard(
                () => MagicRegistry.Discover(CLAPI.Modules.PluginAssemblies),
                "discovering custom magic definitions");
            CLAPI.Errors.Guard(MagicKindInjector.Inject, "injecting custom MKind entries");
        }

        internal static void Update() => MagicRuntimeHost.Update();
    }
}
