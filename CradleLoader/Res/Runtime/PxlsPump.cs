using System;
using System.Collections.Generic;
using CradleLoader.Res.Loaders;

namespace CradleLoader.Res.Runtime
{
    /// <summary>In-flight PXLS loads, advanced frame by frame on <see cref="ResPump.Tick"/> (only PXLS loads span frames).</summary>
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
        /// Whether a same-named title is held by a load that was asked to release but is not torn down yet. This happens when it is released before parsing finishes;
        /// <c>PxlsLoader</c> has not reclaimed the title yet, so reloading right away fails and the caller should retry with another title.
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
            // try/catch per load: one failing load does not affect the completion of other PXLS loads.
            for (int i = inFlight.Count - 1; i >= 0; i--)
            {
                PxlsLoadOperation operation = inFlight[i];

                try
                {
                    operation.Tick();
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, "ticking a PXLS load operation");
                }

                if (operation.IsDone)
                {
                    inFlight.RemoveAt(i);
                }
            }
        }
    }
}
