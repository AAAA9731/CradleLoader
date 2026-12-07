using System;
using System.Collections.Generic;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// Cancellation pump. After the vanilla entity is killed or the map changes, the instance no longer gets holder Ticks, but the author's <c>finally</c> may still have cleanup spanning an <c>await</c>.
    /// The pump keeps advancing these instances every frame and releases them only when the Task ends; otherwise <c>finally</c> would stall at an <c>await</c> and objects would never be recycled.
    /// </summary>
    internal sealed class MagicCancellationPump
    {
        /// <summary>Pumps at most 600 frames after cancellation. Instances that time out are force-released, so a broken <c>finally</c> cannot hold the pump forever.</summary>
        private const int GraceTicks = 600;

        private readonly List<Entry> draining = new List<Entry>();

        /// <summary>Takes over an instance whose cancellation has been requested. Instances that already ended or never started are released directly without entering the pump.</summary>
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
                    CLAPI.Errors.Report(ex, "draining cancelled magic " + entry.Instance.Definition.Id);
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

        /// <summary>Releases all instances in the pump immediately, without waiting for their <c>finally</c>.</summary>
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
