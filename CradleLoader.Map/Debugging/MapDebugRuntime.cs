using System;
using CradleLoader.Map.Internal;
using UnityEngine;
using UnityEngine.InputSystem;
using XX;

namespace CradleLoader.Map.Debugging
{
    internal static class MapDebugRuntime
    {
        static GameObject root;

        internal static bool IsEnabled { get; private set; }

        internal static void Start(bool hotReloadEnabled)
        {
            IsEnabled = true;

            root = new GameObject("CradleLoader.Map Debug");
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.AddComponent<MapDebugOverlay>();
            if (hotReloadEnabled) PmapHotReloadServer.Start();
            Debug.Log("[CradleLoader.Map] F11 opens the map inspector and full-scene PNG exporter.");
        }

        internal static void Update()
        {
            if (!IsEnabled) return;
            try
            {
                if (IN.getKD(Key.F11) && KEY.getModifier() == MODIF.NONE)
                    MapDebugPage.Toggle();
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "CradleLoader.Map F11 debug hotkey", typeof(MapDebugRuntime).Assembly);
            }
        }

        internal static void Shutdown()
        {
            if (!IsEnabled) return;
            MapDebugPage.Shutdown();
            if (root != null)
            {
                UnityEngine.Object.Destroy(root);
                root = null;
            }
            IsEnabled = false;
        }
    }
}
