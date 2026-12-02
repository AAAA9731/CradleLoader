using System;
using System.Collections.Generic;
using System.Reflection;

namespace CradleLoader.API
{
    /// <summary>
    /// 游戏层的会话级服务：就绪门控，以及由 <see cref="Plugin"/> 驱动的回调派发点。
    /// 服务的是 CradleLoader 自身子系统（资源、本地化、PUI），不属于下游模组的公开 API。
    /// </summary>
    internal static class GameSessionRuntime
    {
        /// <summary><c>MTRX.loaded</c> 等于 7 才算全部就绪：图标、Shader、私有初始化与音频 sheet 都完成。</summary>
        const int ReadyStage = 7;

        static readonly List<Action> pendingReady = new(4);

        static bool readyAnnounced;

        /// <summary>游戏资源是否已完全就绪；此之前碰 <c>MTRX.OMI</c>/<c>OMeshImages</c> 会 NullReferenceException。</summary>
        internal static bool IsReady => CLAPI.Game.Assets.LoadStage == ReadyStage;

        /// <summary>注册一个"等就绪后执行"的回调；已就绪则立即执行，否则排队等资源就绪的那一刻统一执行。</summary>
        internal static void WhenReady(Action action)
        {
            if (action == null)
            {
                return;
            }

            // 刚就绪、排着的那批还没跑完时，新来的也排在它们后面，保持注册顺序。
            if (SafeIsReady && pendingReady.Count == 0)
            {
                action();
                return;
            }

            pendingReady.Add(action);
        }

        /// <summary>防御性读取：极早期访问游戏内部状态若抛异常，当作"还没好"处理，避免拖垮整条初始化链路。</summary>
        static bool SafeIsReady
        {
            get
            {
                try
                {
                    return IsReady;
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogWarning(
                        $"[CradleLoader] Exception while probing asset readiness; treating it as not ready: {ex.Message}");
                    return false;
                }
            }
        }

        /// <summary>由 <see cref="Plugin.Update"/> 每帧调用：派发到此为止发生的事件。</summary>
        internal static void Pump()
        {
            GameRuntime.Pump();
            Infra.CallbackRuntime.Drain();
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

        /// <summary>由 <see cref="Plugin.LateUpdate"/> 每帧调用。</summary>
        internal static void PumpLate()
        {
            // 兜底 Update 之后、LateUpdate 之前发生的任何入队。
            Infra.CallbackRuntime.Drain();

            // 这一帧的回调都发完了，此刻清理失效的包装器表条目才安全。
            GameRuntime.Sweep();
        }

        /// <summary>世界卸载/回到标题：让全部游戏实例作废。</summary>
        internal static void ResetWorld() => GameRuntime.ResetWorld();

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
                    // 面包屑：下游模组"就绪后要做的重活"，最容易卡住，方便看门狗定位。
                    using (CLAPI.Health.Activity(
                        $"WhenReady callback ({Describe(action)})", action.Method?.DeclaringType?.Assembly))
                    {
                        action();
                    }
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, "WhenReady callback", action.Method?.DeclaringType?.Assembly);
                    Plugin.Logger.LogError("[CradleLoader] A WhenReady callback threw an exception; ignored.");
                }
            }
        }

        /// <summary>面包屑用的一句话："类型.方法"；委托本身没有方法信息时给个占位。</summary>
        static string Describe(Delegate callback)
        {
            MethodInfo method = callback?.Method;
            if (method == null)
            {
                return "?";
            }

            string owner = method.DeclaringType?.Name ?? method.DeclaringType?.FullName;
            return owner != null ? $"{owner}.{method.Name}" : method.Name;
        }
    }
}
