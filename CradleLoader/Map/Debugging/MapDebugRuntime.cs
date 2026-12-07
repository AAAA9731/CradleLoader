using CradleLoader.Map.Internal;
using UnityEngine;

namespace CradleLoader.Map.Debugging
{
    internal static class MapDebugRuntime
    {
        static GameObject root;

        /// <summary>Called the first time the Map debug page is drawn: creates a persistent GameObject with <see cref="MapDebugOverlay"/>; returns immediately afterwards.</summary>
        internal static void EnsureOverlay()
        {
            if (root != null)
                return;

            root = new GameObject("CradleLoader.Map Debug");
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.AddComponent<MapDebugOverlay>();
        }
    }
}
