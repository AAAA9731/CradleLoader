using System;
using System.Collections.Generic;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// 取消泵。原版实体被击杀或换图后，实例不再有 holder 的 Tick；但作者的 <c>finally</c> 里可能还有跨 <c>await</c> 的清理。
    /// 泵每帧继续推进这些实例，直到 Task 结束才释放；否则 <c>finally</c> 会停在 <c>await</c> 上，对象永远不回收。
    /// </summary>
    internal sealed class MagicCancellationPump
    {
        /// <summary>取消后最多泵 600 帧。超时的实例强制释放，防止写坏的 <c>finally</c> 永久占住泵。</summary>
        private const int GraceTicks = 600;

        private readonly List<Entry> draining = new List<Entry>();

        /// <summary>接手一个已请求取消的实例。已结束或从未启动的实例直接释放，不进泵。</summary>
        internal void Adopt(MagicRuntimeInstance instance)
        {
            if (instance == null)
            {
                return;
            }

            if (instance.IsFinished || !instance.IsStarted)
            {
                instance.Release();
                return;
            }

            draining.Add(new Entry(instance));
        }

        internal void Update(float deltaFrames)
        {
            for (int i = draining.Count - 1; i >= 0; i--)
            {
                Entry entry = draining[i];
                bool alive;

                try
                {
                    alive = entry.Instance.Tick(deltaFrames);
                }
                catch (Exception ex)
                {
                    MagicLog.Error(
                        "Draining magic " + entry.Instance.Definition.Id + " threw; releasing it now: " + ex.Message);
                    alive = false;
                }

                entry.Ticks++;

                if (alive && entry.Ticks < GraceTicks)
                {
                    draining[i] = entry;
                    continue;
                }

                if (alive)
                {
                    MagicLog.Warn(
                        "Magic " + entry.Instance.Definition.Id + " instance " + entry.Instance.InstanceId +
                        " did not finish within " + GraceTicks + " ticks after cancellation; releasing it anyway.");
                }

                draining.RemoveAt(i);
                entry.Instance.Release();
            }
        }

        /// <summary>立即释放泵中的全部实例，不等它们的 <c>finally</c> 结束。</summary>
        internal void Clear()
        {
            foreach (Entry entry in draining)
            {
                entry.Instance.Release();
            }

            draining.Clear();
        }

        private struct Entry
        {
            internal Entry(MagicRuntimeInstance instance)
            {
                Instance = instance;
                Ticks = 0;
            }

            internal MagicRuntimeInstance Instance { get; }

            internal int Ticks { get; set; }
        }
    }
}
