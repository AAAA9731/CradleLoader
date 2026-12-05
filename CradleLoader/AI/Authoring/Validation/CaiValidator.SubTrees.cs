#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace CradleLoader.AI.Authoring;

public static partial class CaiValidator
{
    /// <summary>SubTree 节点里写被引用行为 id 的端口。</summary>
    public const string SubTreeBehaviorPort = "behavior";

    /// <summary>SubTree 节点引用的行为 id；端口不是字符串时为 null。</summary>
    public static string? SubTreeTarget(CaiNode node)
        => node.Ports.TryGetValue(SubTreeBehaviorPort, out JToken? value) && value?.Type == JTokenType.String
            ? (string?)value
            : null;

    /// <summary>行为直接引用的行为 id：所有树里的 SubTree，去重，按出现顺序。</summary>
    public static IReadOnlyList<string> SubTreeReferences(CaiDocument document)
        => document.Trees.SelectMany(t => t.Nodes)
            .Where(n => n.Type == "SubTree")
            .Select(SubTreeTarget)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// 从 <paramref name="start"/> 沿引用往下走，能走回 <paramref name="home"/> 时返回路径（start … home），否则 null。
    /// 不经过 home 的环（别的行为之间自成的环）不算，也不会死循环。运行时和编辑器共用。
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
    /// SubTree 引用别的行为（按行为 id）。引用自己是错误。给了 <paramref name="resolveBehavior"/>（编辑器按项目里的 .cai 和内置行为查）时，
    /// 再查被引用的行为在不在（找不到只警告：可能由别的模组提供），以及会不会绕回本行为。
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

                // 本文档用编辑器里的当前内容，不用 resolve 回来的存盘版本。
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
