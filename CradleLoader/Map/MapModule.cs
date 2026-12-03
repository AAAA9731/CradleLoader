using CradleLoader.Map.Debugging;
using CradleLoader.Map.Internal;

namespace CradleLoader.Map
{
    /// <summary>自定义地图：运行时、PNG 导出与调试页。</summary>
    internal static class MapModule
    {
        static bool initialized;

        internal static void Initialize()
        {
            if (initialized) return;
            initialized = true;

            MapRuntime.Initialize();
            MapDebugRuntime.Start();
        }

        internal static void Update()
        {
            MapRuntime.Update();
            MapPngExportRuntime.Update();
        }

        internal static void LateUpdate() => MapPngExportRuntime.LateUpdate();

        internal static void Shutdown()
        {
            MapDebugRuntime.Shutdown();
            MapPngExportRuntime.Shutdown();
            MapRuntime.Shutdown();
        }
    }
}
