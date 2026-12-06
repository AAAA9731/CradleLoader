using System;
using System.Collections.Generic;
using CradleLoader.Res.Loaders;

namespace CradleLoader.Res.Runtime
{
    /// <summary>在途的 PXLS 加载，挂在 <see cref="ResPump.Tick"/> 上逐帧推进（只有 PXLS 要跨帧加载）。</summary>
    internal static class PxlsPump
    {
        private static readonly List<PxlsLoadOperation> inFlight = new List<PxlsLoadOperation>();
        private static bool subscribed;

        internal static void Enqueue(PxlsLoadOperation operation)
        {
            EnsureSubscribed();
            inFlight.Add(operation);
        }

        /// <summary>
        /// 同名 title 是否正被一个已请求释放、还没拆完的加载占着。解析完成前就释放时会出现这种情况，
        /// 此时 <c>PxlsLoader</c> 的 title 还没回收，马上重新加载会失败，调用方应换一个 title 再试。
        /// </summary>
        internal static bool IsTitlePendingTeardown(string title)
        {
            foreach (PxlsLoadOperation operation in inFlight)
            {
                if (operation.IsPendingTeardownOf(title))
                {
                    return true;
                }
            }

            return false;
        }

        private static void EnsureSubscribed()
        {
            if (subscribed)
            {
                return;
            }

            subscribed = true;
            ResPump.Tick += Advance;
        }

        private static void Advance(FrameBudget budget)
        {
            // 逐个 try/catch：一个加载出错不影响其它 PXLS 收尾。
            for (int i = inFlight.Count - 1; i >= 0; i--)
            {
                PxlsLoadOperation operation = inFlight[i];

                try
                {
                    operation.Tick();
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogError($"[CradleLoader.Res] PxlsLoadOperation.Tick threw an exception: {ex}");
                }

                if (operation.IsDone)
                {
                    inFlight.RemoveAt(i);
                }
            }
        }
    }
}
