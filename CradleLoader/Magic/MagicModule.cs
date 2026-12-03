using CradleLoader.Magic.Game;
using CradleLoader.Magic.Runtime;

namespace CradleLoader.Magic
{
    /// <summary>自定义魔法：发现模组的魔法定义、注入 MKind 条目，并每帧推进运行中的实例。</summary>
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

        internal static void Shutdown() => MagicRuntimeHost.Shutdown();
    }
}
