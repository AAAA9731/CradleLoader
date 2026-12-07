#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace CradleLoader.AI.Authoring;

public static partial class CaiValidator
{
    /// <summary>Tree table checks: unique tree ids, globally unique node ids, total node limit, and mainTree exists.</summary>
    /// <returns>Map from id to tree, holding only trees with a valid, unique id; later SubTree checks go by it.</returns>
    static Dictionary<string, CaiTree> ValidateTrees(CaiDocument document, CaiNodeCatalog? catalog,
        List<CaiDiagnostic> result)
    {
        var trees = new Dictionary<string, CaiTree>(StringComparer.Ordinal);
        var globalNodeIds = new HashSet<string>(StringComparer.Ordinal);
        int nodeCount = 0;
        foreach (CaiTree tree in document.Trees)
        {
            if (string.IsNullOrWhiteSpace(tree.Id))
            {
                result.Add(Error("CAI0101", "Tree id is required."));
                continue;
            }
            if (trees.ContainsKey(tree.Id)) result.Add(Error("CAI0102", $"Duplicate tree id '{tree.Id}'.", tree.Id));
            else trees.Add(tree.Id, tree);

            nodeCount += tree.Nodes.Count;
            foreach (CaiNode node in tree.Nodes)
                if (!string.IsNullOrWhiteSpace(node.Id) && !globalNodeIds.Add(node.Id))
                    result.Add(Error("CAI0010", $"Node id '{node.Id}' is duplicated across trees.", tree.Id, node.Id));

            ValidateTree(tree, catalog, document.BehaviorParameters, result);
        }

        if (nodeCount > MaxNodes) result.Add(Error("CAI0008", $"At most {MaxNodes} nodes are allowed."));
        if (!trees.ContainsKey(document.MainTree)) result.Add(Error("CAI0009", $"mainTree '{document.MainTree}' does not exist."));
        return trees;
    }

    /// <summary>Node graph integrity of one tree: the root exists and has no parent, every node is reachable, parent-child edges are valid, no cycles, and nodes match the catalog.</summary>
    static void ValidateTree(CaiTree tree, CaiNodeCatalog? catalog, Dictionary<string, CaiBehaviorParameter> parameters,
        List<CaiDiagnostic> result)
    {
        Dictionary<string, CaiNode> nodes = CollectNodes(tree, result);
        if (string.IsNullOrWhiteSpace(tree.Root) || !nodes.ContainsKey(tree.Root))
            result.Add(Error("CAI0204", $"Root node '{tree.Root}' does not exist.", tree.Id));

        var parents = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (CaiNode node in nodes.Values)
        {
            CaiNodeDescriptor? descriptor = ResolveDescriptor(tree, node, catalog, result);
            if (descriptor != null) ValidateAgainstDescriptor(tree, node, descriptor, parameters, result);
            ValidateChildren(tree, node, nodes, parents, result);
        }

        if (nodes.ContainsKey(tree.Root) && parents.ContainsKey(tree.Root))
            result.Add(Error("CAI0213", "Root node cannot have a parent.", tree.Id, tree.Root));
        foreach (string id in nodes.Keys)
            if (id != tree.Root && !parents.ContainsKey(id))
                result.Add(Error("CAI0214", $"Node '{id}' is not reachable from the root.", tree.Id, id));

        if (CaiGraph.TryFindCycle(nodes.Keys, id => ChildrenOf(nodes, id), out string cycleAt))
            result.Add(Error("CAI0215", "The tree contains a cycle.", tree.Id, cycleAt));
    }

    /// <summary>Collects nodes and checks that id/type are present and unique; nodes with a blank or duplicate id are left out of the returned table.</summary>
    static Dictionary<string, CaiNode> CollectNodes(CaiTree tree, List<CaiDiagnostic> result)
    {
        var nodes = new Dictionary<string, CaiNode>(StringComparer.Ordinal);
        foreach (CaiNode node in tree.Nodes)
        {
            if (string.IsNullOrWhiteSpace(node.Id))
            {
                result.Add(Error("CAI0201", "Node id is required.", tree.Id));
                continue;
            }
            if (nodes.ContainsKey(node.Id)) result.Add(Error("CAI0202", $"Duplicate node id '{node.Id}'.", tree.Id, node.Id));
            else nodes.Add(node.Id, node);
            if (string.IsNullOrWhiteSpace(node.Type)) result.Add(Error("CAI0203", "Node type is required.", tree.Id, node.Id));
        }
        return nodes;
    }

    /// <summary>With a null catalog node types are not checked; with a catalog only unknown types are errors.</summary>
    static CaiNodeDescriptor? ResolveDescriptor(CaiTree tree, CaiNode node, CaiNodeCatalog? catalog,
        List<CaiDiagnostic> result)
    {
        if (catalog == null) return null;
        if (catalog.TryGet(node.Type, out CaiNodeDescriptor descriptor)) return descriptor;
        result.Add(Error("CAI0205", $"Unknown node type '{node.Type}'.", tree.Id, node.Id));
        return null;
    }

    /// <summary>Node vs. catalog consistency: child count fits the kind, and ports are complete, known and of the right type.</summary>
    static void ValidateAgainstDescriptor(CaiTree tree, CaiNode node, CaiNodeDescriptor descriptor,
        Dictionary<string, CaiBehaviorParameter> parameters, List<CaiDiagnostic> result)
    {
        bool leaf = descriptor.Kind == CaiNodeKind.Action || descriptor.Kind == CaiNodeKind.Condition ||
                    descriptor.Kind == CaiNodeKind.SubTree;
        if (leaf && node.Children.Count != 0)
            result.Add(Error("CAI0206", $"{descriptor.Kind} node cannot have children.", tree.Id, node.Id));
        if (descriptor.Kind == CaiNodeKind.Decorator && node.Children.Count != 1)
            result.Add(Error("CAI0207", "Decorator node must have exactly one child.", tree.Id, node.Id));

        foreach (CaiPortDescriptor port in descriptor.Ports)
            if (port.Required && !node.Ports.ContainsKey(port.Name))
                result.Add(Error("CAI0208", $"Required port '{port.Name}' is missing.", tree.Id, node.Id));
        foreach (string port in node.Ports.Keys)
            if (!descriptor.Ports.Any(x => x.Name == port))
                result.Add(Error("CAI0209", $"Unknown port '{port}'.", tree.Id, node.Id));
        foreach (CaiPortDescriptor port in descriptor.Ports)
            if (node.Ports.TryGetValue(port.Name, out JToken? value))
                ValidatePortValue(tree, node, port, value, parameters, result);
    }

    /// <summary>Parent-child edges: a child must exist, cannot repeat, and cannot have a second parent. Also records parent links in <paramref name="parents"/>.</summary>
    static void ValidateChildren(CaiTree tree, CaiNode node, Dictionary<string, CaiNode> nodes,
        Dictionary<string, string> parents, List<CaiDiagnostic> result)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string child in node.Children)
        {
            if (!nodes.ContainsKey(child)) result.Add(Error("CAI0210", $"Child node '{child}' does not exist.", tree.Id, node.Id));
            if (!seen.Add(child)) result.Add(Error("CAI0211", $"Child node '{child}' is repeated.", tree.Id, node.Id));
            if (parents.TryGetValue(child, out string existing))
                result.Add(Error("CAI0212", $"Node '{child}' has multiple parents ('{existing}' and '{node.Id}').", tree.Id, child));
            else parents[child] = node.Id;
        }
    }

    /// <summary>Outgoing edges for the cycle check; references to missing children were already reported as CAI0210 and count as no edge here.</summary>
    static IEnumerable<string> ChildrenOf(Dictionary<string, CaiNode> nodes, string id)
        => nodes.TryGetValue(id, out CaiNode node) ? node.Children : Enumerable.Empty<string>();
}
