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
        static IDisposable hotkey;

        internal static bool IsEnabled { get; private set; }

        internal static void Start(bool hotReloadEnabled)
        {
            IsEnabled = true;

            root = new GameObject("CradleLoader.Map Debug");
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.AddComponent<MapDebugOverlay>();
            if (hotReloadEnabled) PmapHotReloadServer.Start();
            hotkey = CradleLoader.Infra.KeyPressHook.Subscribe(Key.F11, OnHotkey);
            Debug.Log("[CradleLoader.Map] F11 opens the map inspector and full-scene PNG exporter.");
        }

        /// <summary>F11 按下的那一刻（带修饰键的组合留给别的功能）。</summary>
        static void OnHotkey()
        {
            if (!IsEnabled) return;
            CLAPI.Errors.Guard(() =>
            {
                if (KEY.getModifier() == MODIF.NONE)
                    MapDebugPage.Toggle();
            }, "CradleLoader.Map F11 debug hotkey", typeof(MapDebugRuntime).Assembly);
        }

        internal static void Shutdown()
        {
            if (!IsEnabled) return;
            hotkey?.Dispose();
            hotkey = null;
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
