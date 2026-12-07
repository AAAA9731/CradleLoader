using System;
using System.Collections.Generic;

namespace CradleLoader.API
{
    /// <summary>
    /// Watches one piece of game state "at the moment of writing". Patches call <see cref="Enter"/>/<see cref="Exit"/> around each write method of that state;
    /// when the outermost write method exits it is compared once and any change is published synchronously on the spot; nested write methods compare only at the outermost, so intermediate states never leak.
    /// When a subscriber changes the same state inside its callback, that change is compared again after this round of publishing (up to <see cref="MaxReruns"/> rounds), so it is not lost.
    /// <para>
    /// While a new game/load rebuilds the whole world (<see cref="BeginRebuild"/> to <see cref="EndRebuild"/>) changes are recorded but not published,
    /// and at the end the current value becomes the new baseline: initial values from a save are not a player action.
    /// </para>
    /// Unity main thread only.
    /// </summary>
    internal abstract class GameStateWatch
    {
        /// <summary>Most extra comparison rounds when callbacks keep changing the same state, so two subscribers changing each other's values cannot loop forever.</summary>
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

        /// <summary>Whether a new game/load whole-world rebuild is in progress.</summary>
        internal static bool Rebuilding => rebuildDepth > 0;

        /// <summary>A write method starts. Without a baseline, records the value before the write first so this write has something to compare against.</summary>
        internal void Enter()
        {
            if (depth++ == 0 && !known)
            {
                Run(publish: false);
            }
        }

        /// <summary>A write method ends (including exit by exception). Compares and publishes on the outermost exit.</summary>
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
            // Reading state during comparison went into a write method again (a lazily recomputing getter, or a subscriber writing again in its callback): do not reenter;
            // note it and compare once more after the outer round finishes comparing and publishing.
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
        /// Reads the current value and compares with the recorded one: records the current value first, then publishes the change synchronously when <paramref name="publish"/> is <c>true</c> (if a subscriber changes the value in its callback, the extra round compares against the new baseline).
        /// Returns whether a value was read: if not (world not built yet, or nobody subscribes so it is not worth comparing) there is no baseline, and it is fetched again before the next write.
        /// </summary>
        protected abstract bool Observe(bool publish);

        /// <summary>A new game/load starts rebuilding the whole world.</summary>
        internal static void BeginRebuild() => rebuildDepth++;

        /// <summary>Rebuild finished: every watch records its current value as the baseline without publishing.</summary>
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
