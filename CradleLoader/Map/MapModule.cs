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
            Scripts.MapScriptRegistry.Initialize();
            Elements.MapElementRegistry.Initialize();
        }

        internal static void Update()
        {
            MapPngExportRuntime.Update();
        }

        internal static void LateUpdate() => MapPngExportRuntime.LateUpdate();
    }
}
