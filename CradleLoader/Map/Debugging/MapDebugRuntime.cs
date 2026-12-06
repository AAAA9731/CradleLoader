using CradleLoader.Map.Internal;
using UnityEngine;

namespace CradleLoader.Map.Debugging
{
    internal static class MapDebugRuntime
    {
        static GameObject root;

        /// <summary>第一次画 Map 调试页时调用：建一个常驻的 GameObject 挂 <see cref="MapDebugOverlay"/>，之后直接返回。</summary>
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
