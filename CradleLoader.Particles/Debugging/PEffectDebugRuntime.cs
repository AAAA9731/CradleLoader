using System;
using UnityEngine;
using UnityEngine.InputSystem;
using XX;

namespace CradleLoader.Particles.Debugging
{
    internal static class PEffectDebugRuntime
    {
        private static GameObject _root;
        private static IDisposable _hotkey;

        internal static bool IsEnabled { get; private set; }

        internal static void Start(bool enabled)
        {
            IsEnabled = enabled;
            if (!enabled)
                return;

            // 原版的 @include 可能被外部文件白名单过滤；additional file 是它公开提供的扩展入口。
#if AIC_030_OR_GREATER
            // 0.30 起多了 MTI 与资源路径；传 null 时走 getParticleScript(key)，即 PEffectParticleScriptPatch 拦截的路径。
            EfParticleManager.addAdditionalFile(PEffectParticleScriptPatch.DebugRuntimeFile, null, null);
#else
            EfParticleManager.addAdditionalFile(PEffectParticleScriptPatch.DebugRuntimeFile);
#endif

            _root = new GameObject("CradleLoader.Particles Debug");
            UnityEngine.Object.DontDestroyOnLoad(_root);
            PEffectDebugPump.EnsureInstance(_root);
            PEffectDebugServer.Start();
            _hotkey = CradleLoader.Infra.KeyPressHook.Subscribe(Key.F9, OnHotkey);
            Debug.Log("[CradleLoader.Particles] .peffect live debug enabled; F9 opens the particle debug page.");
        }

        /// <summary>F9 按下的那一刻（带修饰键的组合留给别的功能）。</summary>
        private static void OnHotkey()
        {
            if (!IsEnabled)
                return;

            CLAPI.Errors.Guard(() =>
            {
                if (KEY.getModifier() == MODIF.NONE)
                    PEffectDebugPage.Toggle();
            }, "CradleLoader.Particles F9 debug hotkey", typeof(PEffectDebugRuntime).Assembly);
        }

        internal static void Shutdown()
        {
            if (!IsEnabled)
                return;

            _hotkey?.Dispose();
            _hotkey = null;
            PEffectDebugPage.Shutdown();
            PEffectDebugServer.Stop();
            PEffectDebugStore.Clear();
            EfParticleManager.remAdditionalFile(PEffectParticleScriptPatch.DebugRuntimeFile);

            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root);
                _root = null;
            }
            IsEnabled = false;
        }
    }
}
