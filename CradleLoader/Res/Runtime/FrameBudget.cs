using System.Diagnostics;

namespace CradleLoader.Res.Runtime
{
    /// <summary>Per-frame time budget; <see cref="ResPump"/> uses it to throttle work per frame.</summary>
    internal sealed class FrameBudget
    {
        private readonly Stopwatch stopwatch = new Stopwatch();
        private double budgetMs;

        internal void Begin(double budgetMilliseconds)
        {
            budgetMs = budgetMilliseconds;
            stopwatch.Restart();
        }

        internal bool HasTimeLeft => stopwatch.Elapsed.TotalMilliseconds < budgetMs;
    }
}
