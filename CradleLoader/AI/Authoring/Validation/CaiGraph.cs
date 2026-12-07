#nullable enable
using System;
using System.Collections.Generic;

namespace CradleLoader.AI.Authoring;

/// <summary>
/// Graph helpers with string nodes. Validation looks for cycles in two places: parent-child edges within a tree and SubTree reference edges between trees;
/// the two used to have separate equivalent depth-first cycle checks, merged into one here.
/// </summary>
static class CaiGraph
{
    /// <summary>
    /// Runs a depth-first traversal from each of <paramref name="roots"/> in turn and finds the first start that reaches a cycle.
    /// Nodes already known to be acyclic are shared across starts, so the whole run is linear.
    /// </summary>
    /// <param name="roots">Start nodes, tried one by one in order.</param>
    /// <param name="childrenOf">Gives the outgoing edges of a node; unknown nodes should return an empty sequence.</param>
    /// <param name="cycleAt">When a cycle is found, the start that found it; otherwise an empty string.</param>
    internal static bool TryFindCycle(IEnumerable<string> roots, Func<string, IEnumerable<string>> childrenOf,
        out string cycleAt)
    {
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var settled = new HashSet<string>(StringComparer.Ordinal);

        bool Visit(string id)
        {
            if (visiting.Contains(id)) return true;
            if (!settled.Add(id)) return false;
            visiting.Add(id);
            foreach (string child in childrenOf(id))
                if (Visit(child)) return true;
            visiting.Remove(id);
            return false;
        }

        foreach (string root in roots)
            if (Visit(root))
            {
                cycleAt = root;
                return true;
            }

        cycleAt = string.Empty;
        return false;
    }
}
