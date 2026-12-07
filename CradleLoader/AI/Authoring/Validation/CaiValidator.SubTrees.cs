#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace CradleLoader.AI.Authoring;

public static partial class CaiValidator
{
    /// <summary>Port of a SubTree node that holds the referenced behavior id.</summary>
    public const string SubTreeBehaviorPort = "behavior";

    /// <summary>Behavior id referenced by a SubTree node; null if the port is not a string.</summary>
    public static string? SubTreeTarget(CaiNode node)
        => node.Ports.TryGetValue(SubTreeBehaviorPort, out JToken? value) && value?.Type == JTokenType.String
            ? (string?)value
            : null;

    /// <summary>Behavior ids referenced directly by a behavior: the SubTrees in all trees, deduplicated, in order of appearance.</summary>
    public static IReadOnlyList<string> SubTreeReferences(CaiDocument document)
        => document.Trees.SelectMany(t => t.Nodes)
            .Where(n => n.Type == "SubTree")
            .Select(SubTreeTarget)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// Follows references down from <paramref name="start"/>; returns the path (start … home) if it leads back to <paramref name="home"/>, otherwise null.
    /// Cycles that do not pass through home (among other behaviors) do not count and do not loop forever. Shared by the runtime and the editor.
    /// </summary>
    public static IReadOnlyList<string>? FindLoopBack(string start, string home, Func<string, IEnumerable<string>?> referencesOf)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var path = new List<string>();

        bool Visit(string id)
        {
            path.Add(id);
            if (string.Equals(id, home, StringComparison.Ordinal)) return true;
            if (visited.Add(id))
            {
                IEnumerable<string>? next = referencesOf(id);
                if (next != null)
                    foreach (string child in next)
                        if (Visit(child)) return true;
            }
            path.RemoveAt(path.Count - 1);
            return false;
        }

        return Visit(start) ? path : null;
    }

    /// <summary>
    /// A SubTree references another behavior (by behavior id). Referencing itself is an error. When <paramref name="resolveBehavior"/> is given (the editor looks up the project's .cai files and built-in behaviors),
    /// also checks whether the referenced behavior exists (only a warning if not found: another mod may provide it) and whether it loops back to this behavior.
    /// </summary>
    static void ValidateSubTrees(CaiDocument document, Dictionary<string, CaiTree> trees,
        Func<string, CaiDocument?>? resolveBehavior, List<CaiDiagnostic> result)
    {
        foreach (CaiTree tree in trees.Values)
        {
            foreach (CaiNode node in tree.Nodes.Where(x => x.Type == "SubTree"))
            {
                string? target = SubTreeTarget(node);
                if (string.IsNullOrWhiteSpace(target))
                {
                    result.Add(Error("CAI0301", "SubTree.behavior must be a behavior id.", tree.Id, node.Id));
                    continue;
                }
                if (string.Equals(target, document.Id, StringComparison.Ordinal))
                {
                    result.Add(Error("CAI0304", $"SubTree cannot run its own behavior '{target}'.", tree.Id, node.Id));
                    continue;
                }
                if (resolveBehavior == null) continue;

                if (resolveBehavior(target!) == null)
                {
                    result.Add(Warning("CAI0302",
                        $"Behavior '{target}' is not in this project or the built-in behaviors; another mod has to provide it.",
                        tree.Id, node.Id));
                    continue;
                }

                // This document uses the editor's current content, not the saved version returned by resolve.
                IReadOnlyList<string>? loop = FindLoopBack(target!, document.Id, id =>
                    string.Equals(id, document.Id, StringComparison.Ordinal)
                        ? SubTreeReferences(document)
                        : resolveBehavior(id) is CaiDocument other ? SubTreeReferences(other) : null);
                if (loop != null)
                    result.Add(Error("CAI0303",
                        $"SubTree references loop back to this behavior: {document.Id} -> {string.Join(" -> ", loop)}.",
                        tree.Id, node.Id));
            }
        }
    }
}
