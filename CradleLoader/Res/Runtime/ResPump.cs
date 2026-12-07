using System;
using UnityEngine;

namespace CradleLoader.Res.Runtime
{
    /// <summary>
    /// The resource system's per-frame pump, on <see cref="ResHost"/>. All <see cref="Tick"/> subscribers share one <see cref="FrameBudget"/>.
    /// </summary>
    internal sealed class ResPump : MonoBehaviour
    {
        private readonly FrameBudget budget = new FrameBudget();

        /// <summary>Raised once per frame with this frame's time budget; subscribers should return early when <see cref="FrameBudget.HasTimeLeft"/> is false.</summary>
        internal static event Action<FrameBudget> Tick;

        private void Update()
        {
            // Run actions queued by finalizers first.
            MainThreadDispatcher.Drain();

            budget.Begin(Settings.CLSettings.ResFrameBudgetMilliseconds);

            try
            {
                Tick?.Invoke(budget);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "running a ResPump tick subscriber");
            }
        }
    }
}
