using CradleLoader.Components;
using CradleLoader.Map.Internal;
using CradleLoader.Map.Debugging;
using System.Linq;

namespace CradleLoader.Map
{
    /// <summary>自定义地图能力的组件入口。</summary>
    public sealed class CLMapComponent : CLComponent
    {
        public override string Id => "CradleLoader.Map";
        public override int Order => 500;

        public override void Awake() => MapRuntime.Initialize();

        public override void Start()
            => MapDebugRuntime.Start(CLAPI.Modules.PluginAssemblies.Any(MapRuntime.HasHotReloadMarker));

        public override void Update()
        {
            MapRuntime.Update();
            MapPngExportRuntime.Update();
            MapDebugRuntime.Update();
        }

        public override void LateUpdate() => MapPngExportRuntime.LateUpdate();

        public override void Shutdown()
        {
            MapDebugRuntime.Shutdown();
            MapPngExportRuntime.Shutdown();
            MapRuntime.Shutdown();
        }
    }
}
