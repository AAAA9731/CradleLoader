using System;
using System.Collections.Generic;
using CradleLoader.Infra;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CradleLoader.UI
{
    /// <summary>
    /// 取消键（Esc，或不在打字时的 X）按下的那一刻分发给所有存活的 <see cref="PUISolution"/>。
    /// 有存活的方案时才挂着按键监听。
    /// </summary>
    internal static class PUISolutionCancelKeys
    {
        private static readonly List<PUISolution> live = new List<PUISolution>();

        private static IDisposable escapeKey;
        private static IDisposable cancelKey;
        private static int lastDispatchFrame = -1;

        internal static void Attach(PUISolution solution)
        {
            if (!live.Contains(solution))
            {
                live.Add(solution);
            }

            if (escapeKey == null)
            {
                // Esc 打字时也算（和 MainMenuAPI.IsCancelInputPressed 一致）；X 是字母键，打字时不算。
                escapeKey = KeyPressHook.Subscribe(Key.Escape, Dispatch, skipWhileTyping: false);
                cancelKey = KeyPressHook.Subscribe(Key.X, Dispatch);
            }
        }

        internal static void Detach(PUISolution solution)
        {
            live.Remove(solution);
            if (live.Count > 0 || escapeKey == null)
            {
                return;
            }

            escapeKey.Dispose();
            cancelKey.Dispose();
            escapeKey = null;
            cancelKey = null;
        }

        private static void Dispatch()
        {
            // 同一帧 Esc 和 X 一起按只算一次取消。
            if (lastDispatchFrame == Time.frameCount)
            {
                return;
            }

            lastDispatchFrame = Time.frameCount;

            // 先复制：触发取消可能让方案自己退出、改动这张表。
            foreach (PUISolution solution in live.ToArray())
            {
                solution.HandleCancelKey();
            }
        }
    }
}
