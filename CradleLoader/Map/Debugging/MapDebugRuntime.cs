using CradleLoader.Map.Internal;
using UnityEngine;

namespace CradleLoader.Map.Debugging
{
    internal static class MapDebugRuntime
    {
        static GameObject root;

        internal static bool IsEnabled { get; private set; }

        internal static void Start()
        {
            IsEnabled = true;

            root = new GameObject("CradleLoader.Map Debug");
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.AddComponent<MapDebugOverlay>();
            Debug.Log("[CradleLoader.Map] Open the console to use the map inspector and full-scene PNG exporter (Map tab).");
        }
    }
}
