using System.Collections.Generic;
using m2d;
using nel;

namespace CradleLoader.API
{
    /// <summary>Marks mods put on battle points (staged, quiet victory), until the points' map closes.</summary>
    internal static class StagedBattleRuntime
    {
        static readonly HashSet<M2LpSummon> Staged = new();
        static readonly HashSet<M2LpSummon> Quiet = new();

        internal static bool IsStaged(M2LpSummon point) => point != null && Staged.Contains(point);

        internal static bool IsQuiet(M2LpSummon point) => point != null && Quiet.Contains(point);

        internal static void Set(M2LpSummon point, bool staged) => Mark(Staged, point, staged);

        internal static void SetQuiet(M2LpSummon point, bool quiet) => Mark(Quiet, point, quiet);

        static void Mark(HashSet<M2LpSummon> set, M2LpSummon point, bool on)
        {
            if (on) set.Add(point);
            else set.Remove(point);
        }

        internal static void MapClosed(Map2d map)
        {
            Staged.RemoveWhere(point => point == null || ReferenceEquals(point.Mp, map));
            Quiet.RemoveWhere(point => point == null || ReferenceEquals(point.Mp, map));
        }

        internal static void End()
        {
            Staged.Clear();
            Quiet.Clear();
        }
    }
}
