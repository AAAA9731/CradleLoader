using System;
using System.Collections.Generic;
using System.Threading;
using nel;
using CradleLoader.Magic.Runtime;

namespace CradleLoader.Magic.Game
{
    /// <summary>
    /// Table of cast instances: maps vanilla <c>MagicItem</c> to middle-layer instances and drives their Tick.
    /// <c>MagicItem</c> is pooled and reused by later casts, and <c>MGContainer.clear</c> also resets <c>id</c> to zero.
    /// So identity compares both the reference and <c>id</c> (see <see cref="MagicRuntimeInstance.OwnsItem"/>); comparing only the reference would treat a reused object as the old instance.
    /// </summary>
    internal static class MagicRuntimeHost
    {
        private static readonly Dictionary<MagicItem, MagicRuntimeInstance> Active =
            new Dictionary<MagicItem, MagicRuntimeInstance>();

        private static readonly MagicCancellationPump Pump = new MagicCancellationPump();

        private static int nextInstanceId;
        private static int mainThreadId;

        /// <summary>Records the game main thread. Author continuations may only resume on this thread.</summary>
        internal static void Initialize()
        {
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        /// <summary>
        /// Per-Tick entry of the holder. On first seeing a <c>MagicItem</c> in its active state, creates the middle-layer instance and calls the author callback once;
        /// afterwards only advances it. Returning false ends the vanilla entity immediately.
        /// </summary>
        internal static bool Run(MagicRegistration registration, MagicItem item, float fcnt)
        {
            if (item == null)
            {
                return false;
            }

            MagicRuntimeInstance instance = Resolve(registration, item);
            if (instance == null)
            {
                return false;
            }

            bool alive;
            try
            {
                alive = instance.Tick(fcnt);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(
                    ex,
                    "ticking magic " + registration.Definition.Id);
                alive = false;
            }

            if (alive)
            {
                return true;
            }

            Active.Remove(item);
            instance.Release();
            return false;
        }

        /// <summary>
        /// Called after vanilla <c>MagicItem.kill</c>: requests cancellation and hands the instance to the cancellation pump. From then on only the pump advances it and the holder stops Ticking;
        /// the pump drives the author Task's <c>finally</c> to completion. Repeated calls have no effect.
        /// </summary>
        internal static void OnKilled(MagicItem item)
        {
            if (item == null || !Active.TryGetValue(item, out MagicRuntimeInstance instance))
            {
                return;
            }

            Active.Remove(item);
            instance.RequestCancel("the vanilla MagicItem was killed");
            Pump.Adopt(instance);
        }

        /// <summary>When a container is destroyed (map change), cancels all its instances and hands them to the cancellation pump.</summary>
        internal static void DropContainer(MGContainer container)
        {
            if (container == null)
            {
                return;
            }

            List<MagicItem> doomed = null;
            foreach (KeyValuePair<MagicItem, MagicRuntimeInstance> entry in Active)
            {
                if (ReferenceEquals(entry.Key.MGC, container))
                {
                    (doomed ?? (doomed = new List<MagicItem>())).Add(entry.Key);
                }
            }

            if (doomed == null)
            {
                return;
            }

            foreach (MagicItem item in doomed)
            {
                MagicRuntimeInstance instance = Active[item];
                Active.Remove(item);
                instance.RequestCancel("the owning MGContainer was destroyed");
                Pump.Adopt(instance);
            }
        }

        /// <summary>Called by Plugin every frame; drives only the cancellation pump. Live instances are driven by the vanilla magic loop.</summary>
        internal static void Update()
        {
            // Instances in the pump are detached from the vanilla magic loop and have no fcnt, so they advance by a fixed 1 frame.
            Pump.Update(1f);
        }

        private static MagicRuntimeInstance Resolve(MagicRegistration registration, MagicItem item)
        {
            if (Active.TryGetValue(item, out MagicRuntimeInstance existing))
            {
                if (existing.OwnsItem(item))
                {
                    return existing;
                }

                // The pooled object was reused by a newer cast without the previous one going through kill. The previous one goes to the pump for cleanup.
                Active.Remove(item);
                existing.RequestCancel("the pooled MagicItem was reused by a newer cast");
                Pump.Adopt(existing);
            }

            MagicRuntimeInstance created;
            try
            {
                created = new MagicRuntimeInstance(
                    registration.Definition,
                    item,
                    ++nextInstanceId,
                    mainThreadId);
                created.Start();
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(
                    ex,
                    "starting magic " + registration.Definition.Id);
                return null;
            }

            Active.Add(item, created);
            return created;
        }
    }
}
