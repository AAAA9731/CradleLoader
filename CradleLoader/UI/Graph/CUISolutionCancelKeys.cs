using System.Collections.Generic;
using XX;

namespace CradleLoader.UI
{
    /// <summary>
    /// 游戏的取消键按下的那一刻分发给所有存活的 <see cref="CUISolution"/>。取消键走原版输入（<c>IN.isCancelPD()</c>），
    /// 跟随玩家改键，键盘的 Esc / X 和手柄都算；有原版输入框正在打字时不算（<see cref="InputFocus.IsTyping"/>）。
    /// 由 Plugin.Update 每帧调 <see cref="Poll"/>，没有存活的方案时什么都不做。
    /// </summary>
    internal static class CUISolutionCancelKeys
    {
        private static readonly List<CUISolution> live = new List<CUISolution>();

        internal static void Attach(CUISolution solution)
        {
            if (!live.Contains(solution))
            {
                live.Add(solution);
            }
        }

        internal static void Detach(CUISolution solution) => live.Remove(solution);

        internal static void Poll()
        {
            if (live.Count == 0 || InputFocus.IsTyping || !IN.isCancelPD())
            {
                return;
            }

            // 先复制：触发取消可能让方案自己退出、改动这张表。
            foreach (CUISolution solution in live.ToArray())
            {
                solution.HandleCancelKey();
            }
        }
    }
}
