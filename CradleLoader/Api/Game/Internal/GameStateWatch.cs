using System;
using System.Collections.Generic;

namespace CradleLoader.API
{
    /// <summary>
    /// 一项游戏状态的"写入那一刻"观察。补丁在这项状态的每个写入方法进出时调 <see cref="Enter"/>/<see cref="Exit"/>，
    /// 最外层那个写入方法退出的那一刻比对一次、有变化当场同步发布；写入方法互相嵌套时只在最外层比一次，中间态不外泄。
    /// 订阅者在回调里又改了同一项状态时，那次改动在本轮发布结束后再比对一次（最多 <see cref="MaxReruns"/> 轮），不会丢。
    /// <para>
    /// 新游戏/读档整体重建世界期间（<see cref="BeginRebuild"/> 到 <see cref="EndRebuild"/>）只记录不发布，
    /// 重建结束时把当前值记成新基线：存档里的初值不是一次玩家操作。
    /// </para>
    /// 只在 Unity 主线程使用。
    /// </summary>
    internal abstract class GameStateWatch
    {
        /// <summary>回调里反复改同一项状态时最多补比几轮，防止两个订阅者互相改值形成死循环。</summary>
        const int MaxReruns = 8;

        static readonly List<GameStateWatch> All = new();
        static int rebuildDepth;

        readonly string context;
        int depth;
        bool known;
        bool observing;
        bool rerun;

        protected GameStateWatch(string context)
        {
            this.context = context;
            All.Add(this);
        }

        /// <summary>是否正处在新游戏/读档的整体重建里。</summary>
        internal static bool Rebuilding => rebuildDepth > 0;

        /// <summary>写入方法开始。还没有基线时先把写入前的值记下来，这一次写入才有东西可比。</summary>
        internal void Enter()
        {
            if (depth++ == 0 && !known)
            {
                Run(publish: false);
            }
        }

        /// <summary>写入方法结束（含抛异常退出）。最外层退出时比对并发布。</summary>
        internal void Exit()
        {
            if (depth == 0)
            {
                return;
            }

            if (--depth == 0)
            {
                Run(publish: rebuildDepth == 0);
            }
        }

        void Run(bool publish)
        {
            // 比对时读状态又走进了写入方法（惰性重算的 getter，或订阅者在回调里又写了一次）：不重入，
            // 记一笔，等外层这一轮比对、发布完再补比一次。
            if (observing)
            {
                rerun = true;
                return;
            }

            observing = true;
            try
            {
                int round = 0;
                do
                {
                    rerun = false;
                    known = Observe(publish && known);
                }
                while (rerun && publish && ++round < MaxReruns);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, context);
            }
            finally
            {
                observing = false;
                rerun = false;
            }
        }

        /// <summary>
        /// 读当前值并与记下的比，<b>先</b>记下当前值，<paramref name="publish"/> 为 <c>true</c> 时再把变化同步发布出去
        /// （订阅者在回调里再改值时，补比的那一轮要拿新基线比）。
        /// 返回这次是否读到了值：读不到（世界还没建好、或没人订阅不值得比）就不算有基线，下次写入前重新取。
        /// </summary>
        protected abstract bool Observe(bool publish);

        /// <summary>新游戏/读档开始整体重建世界。</summary>
        internal static void BeginRebuild() => rebuildDepth++;

        /// <summary>重建结束：所有观察项把当前值记成基线，不发布。</summary>
        internal static void EndRebuild()
        {
            if (rebuildDepth == 0 || --rebuildDepth > 0)
            {
                return;
            }

            foreach (GameStateWatch watch in All)
            {
                if (watch.depth == 0)
                {
                    watch.Run(publish: false);
                }
            }
        }
    }
}
