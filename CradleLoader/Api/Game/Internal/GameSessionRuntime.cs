using System;
using System.Collections.Generic;

namespace CradleLoader.API
{
    /// <summary>
    /// 游戏层的会话级服务：资源就绪门控、世界的开始/结束，以及由 <see cref="Plugin"/> 驱动的每帧泵。
    /// </summary>
    internal static class GameSessionRuntime
    {
        static readonly List<Action> pendingReady = new(4);

        static bool readyAnnounced;

        /// <summary>当前是否有一个已经开始、还没结束的世界；保证 <c>WorldStarted</c>/<c>WorldEnded</c> 成对出现。</summary>
        static bool worldActive;

        /// <summary>
        /// 游戏资源是否已完全就绪；此前碰 <c>MTRX.OMI</c>/<c>OMeshImages</c> 会 NullReferenceException。
        /// 读的是 <c>MTRX.loaded</c> 字段，不是 <c>MTRX.prepared</c>：那个 getter 有副作用，会推进加载阶段。
        /// </summary>
        internal static bool IsReady
        {
            get
            {
                try
                {
                    // MTRX.loaded 等于 7 才算全部就绪：图标、Shader、私有初始化与音频 sheet 都完成。
                    return XX.MTRX.loaded == 7;
                }
                catch (Exception ex)
                {
                    // 极早期访问游戏内部状态若抛异常，当作"还没好"处理，避免拖垮整条初始化链路。
                    Plugin.Logger.LogWarning(
                        $"[CradleLoader] Exception while probing asset readiness; treating it as not ready: {ex.Message}");
                    return false;
                }
            }
        }

        /// <summary>当前是否有一个已经开始、还没结束的世界（新游戏或读档之后，回标题之前）。</summary>
        internal static bool IsWorldActive => worldActive;

        /// <summary>注册一个"等就绪后执行"的回调；已就绪则立即执行，否则排队等资源就绪后统一执行。</summary>
        internal static void WhenReady(Action action)
        {
            // 刚就绪、排着的那批还没跑完时，新来的也排在它们后面，保持注册顺序。
            if (IsReady && pendingReady.Count == 0)
            {
                action();
                return;
            }

            pendingReady.Add(action);
        }

        /// <summary>
        /// 由 <c>MTRX.prepared</c> 的补丁在资源加载走到最后一步（<c>MTRX.loaded</c> 变成 7）的那一刻调用，只有第一次算数。
        /// 排着的"就绪后执行"回调进回调队列，不在原版加载流程的调用栈里跑。
        /// </summary>
        internal static void OnAssetsReady()
        {
            if (readyAnnounced)
            {
                return;
            }

            readyAnnounced = true;
            Plugin.Logger.LogMessage(
                $"[CradleLoader] Game assets became ready at frame {UnityEngine.Time.frameCount}.");
            Infra.CallbackRuntime.Enqueue(DrainReady);
        }

        /// <summary>由 <see cref="Plugin.Update"/> 每帧调用：回收播完的音效，派发排队的内部回调。</summary>
        internal static void Pump()
        {
            GameAudioRuntime.Pump();
            Infra.CallbackRuntime.Drain();
        }

        /// <summary>由 <see cref="Plugin.LateUpdate"/> 每帧调用：兜底 Update 之后、LateUpdate 之前发生的任何入队。</summary>
        internal static void PumpLate() => Infra.CallbackRuntime.Drain();

        /// <summary>世界（新游戏或读档）建好了。</summary>
        internal static void WorldStarted(bool fromSave)
        {
            worldActive = true;
            Plugin.Logger.LogMessage($"[CradleLoader] World started ({(fromSave ? "from save" : "new game")}).");
            GameCallbackChannels.WorldStarted.Publish(() => new WorldStartedEventArgs(fromSave));
        }

        /// <summary>世界要卸载了（回标题，或在游戏里读档前丢掉当前世界）；没有开始过的世界不发。</summary>
        internal static void WorldEnding()
        {
            if (!worldActive)
            {
                return;
            }

            worldActive = false;
            GameCallbackChannels.WorldEnded.Publish(() => new WorldEndedEventArgs());
            GameAudioRuntime.ReleaseAll();
        }

        static void DrainReady()
        {
            if (pendingReady.Count == 0)
            {
                return;
            }

            // 先复制再清空：避免回调内部再次调用 WhenReady 新加入的项被这轮 Clear 误删。
            var toRun = new List<Action>(pendingReady);
            pendingReady.Clear();

            foreach (Action action in toRun)
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, "WhenReady callback");
                }
            }
        }
    }
}
