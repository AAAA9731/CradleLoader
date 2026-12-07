#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using CradleLoader.AI.Authoring;
using CradleLoader.API;
using m2d;

namespace CradleLoader.AI;

internal sealed class CompiledBehavior
{
    internal CompiledBehavior(string id, string mainTree, Dictionary<string, CaiTree> trees, Dictionary<string, object?> defaults,
        Dictionary<string, string> parameterTypes, IReadOnlyList<string> references)
    {
        Id = id;
        MainTree = mainTree;
        Trees = trees;
        Defaults = defaults;
        ParameterTypes = parameterTypes;
        References = references;
    }
    internal string Id { get; }
    internal string MainTree { get; }
    internal Dictionary<string, CaiTree> Trees { get; }
    /// <summary>Parameter defaults declared in this file, not those of referenced behaviors. See <see cref="BehaviorRepository"/> for effective values.</summary>
    internal Dictionary<string, object?> Defaults { get; }
    /// <summary>Parameter types declared in this file, not those of referenced behaviors.</summary>
    internal Dictionary<string, string> ParameterTypes { get; }
    /// <summary>Behavior ids referenced directly by SubTrees.</summary>
    internal IReadOnlyList<string> References { get; }

    /// <summary>
    /// Compiles the main tree into a root node. Referenced behaviors are looked up in <see cref="BehaviorRepository"/> only here, because load order is not fixed.
    /// <paramref name="expanded"/> true means it is expanded as another behavior's SubTree, and node ids get a "behaviorId/" prefix.
    /// </summary>
    internal BehaviorNode CreateRoot(bool expanded)
        => BehaviorRepository.WithCreating(Id, () => BehaviorCompiler.CompileTree(Trees[MainTree], expanded ? Id + "/" : string.Empty));
}

internal static class BehaviorCompiler
{
    /// <summary>Built-in catalog. Used for validation at compile time and supplies default port values. Read-only.</summary>
    static readonly CaiNodeCatalog Catalog = CaiNodeCatalog.CreateBuiltIn();

    internal static CompiledBehavior Compile(CaiDocument document)
    {
        IReadOnlyList<CaiDiagnostic> diagnostics = CaiValidator.Validate(document, Catalog);
        if (CaiValidator.HasErrors(diagnostics)) throw new InvalidOperationException(string.Join(Environment.NewLine, diagnostics));
        var trees = document.Trees.ToDictionary(x => x.Id, StringComparer.Ordinal);
        var defaults = document.BehaviorParameters.ToDictionary(x => x.Key, x => BehaviorValues.FromJson(x.Value.Default), StringComparer.Ordinal);
        var types = document.BehaviorParameters.ToDictionary(x => x.Key, x => x.Value.Type, StringComparer.Ordinal);
        return new CompiledBehavior(document.Id, document.MainTree, trees, defaults, types, CaiValidator.SubTreeReferences(document));
    }

    /// <param name="tree">Tree to compile.</param>
    /// <param name="nodePrefix">"behaviorId/" when expanded, otherwise an empty string.</param>
    internal static BehaviorNode CompileTree(CaiTree tree, string nodePrefix)
    {
        var nodes = tree.Nodes.ToDictionary(x => x.Id, StringComparer.Ordinal);
        BehaviorNode CompileNode(string key)
        {
            CaiNode node = nodes[key];
            string id = nodePrefix + key;
            var children = node.Children.Select(CompileNode).ToArray();
            BehaviorNode compiled = node.Type switch
            {
                "Sequence" => new SequenceNode(id, children),
                "Fallback" => new FallbackNode(id, children),
                "ReactiveSequence" => new ReactiveNode(id, children, true),
                "ReactiveFallback" => new ReactiveNode(id, children, false),
                "Parallel" => new ParallelNode(id, children, Threshold(node, "successPolicy"), Threshold(node, "failurePolicy")),
                "WeightedSelector" => new WeightedSelectorNode(id, children, Weights(node)),
                "Inverter" => new InverterNode(id, children[0]),
                "Succeeder" => new SucceederNode(id, children[0]),
                "Cooldown" => new TimedDecoratorNode(id, children[0], Number(node, "seconds"), true),
                "Timeout" => new TimedDecoratorNode(id, children[0], Number(node, "seconds"), false),
                "Repeat" => new RepeatNode(id, children[0], Integer(node, "count")),
                "Chance" => new ChanceNode(id, children[0], Number(node, "probability")),
                "SubTree" => BehaviorRepository.CreateSubTreeRoot(String(node, CaiValidator.SubTreeBehaviorPort)),
                "AlwaysSuccess" => new DelegateNode(id, _ => NodeStatus.Success),
                "AlwaysFailure" => new DelegateNode(id, _ => NodeStatus.Failure),
                "HasTarget" => new DelegateNode(id, c => c.Actor.Target != null ? NodeStatus.Success : NodeStatus.Failure),
                "ClearTarget" => new DelegateNode(id, c => { c.Actor.ClearTarget(); return NodeStatus.Success; }),
                "TargetInRange" => new DelegateNode(id, TargetInRangeTick(Number(node, "range"))),
                "FaceTarget" => new DelegateNode(id, FaceTarget),
                "MoveToTarget" => new MoveToTargetNode(id, Number(node, "speed"), Number(node, "stopDistance")),
                "AttackTarget" => new AttackTargetNode(id, Number(node, "range"), Integer(node, "damage"), Number(node, "cooldown")),
                "Wait" => new WaitNode(id, Number(node, "seconds")),
                "NativeAction" => new NativeActionNode(id, NativeActionType(node), Integer(node, "priority"), Boolean(node, "waitRecovery")),
                "NativeMoveTo" => new NativeMoveToNode(id, Number(node, "stopDistance")),
                "NativeFindTarget" => new NativeFindTargetNode(id),
                "CastMagic" => new CastMagicNode(id, String(node, "magic"), Boolean(node, "waitFinish")),
                _ => throw new InvalidOperationException($"Unsupported behavior node '{node.Type}'."),
            };
            // SubTree returns the referenced behavior's root node, which keeps its own TypeName.
            if (node.Type != "SubTree") compiled.TypeName = node.Type;
            return compiled;
        }
        return CompileNode(tree.Root);
    }

    /// <summary>Default port value defined in the catalog for the node type; null if the catalog has no such port.</summary>
    static object? DefaultOf(CaiNode node, string key)
        => Catalog.TryGet(node.Type, out CaiNodeDescriptor descriptor) && descriptor.TryGetPort(key, out CaiPortDescriptor port)
            ? port.DefaultValue
            : null;

    static double DefaultNumber(CaiNode node, string key)
    {
        object? value = DefaultOf(node, key);
        if (value == null) throw new InvalidOperationException($"Port '{node.Type}.{key}' has no default value.");
        return Convert.ToDouble(value, CultureInfo.InvariantCulture);
    }

    /// <summary>WeightedSelector weights. Defaults to null, meaning equal weights. Validation guarantees a non-negative array as long as the child count.</summary>
    static double[]? Weights(CaiNode node)
    {
        if (!node.Ports.TryGetValue("weights", out JToken? value)) return null;
        if (value is not JArray items) throw new InvalidOperationException($"Port '{node.Id}.weights' must be an array.");
        return items.Select(x => (double)x).ToArray();
    }

    /// <summary>Parallel policy ports. SucceedOnOne and FailOnOne map to One, SucceedOnAll and FailOnAll map to All.</summary>
    static ParallelThreshold Threshold(CaiNode node, string key)
    {
        string? policy = node.Ports.TryGetValue(key, out JToken? value) ? (string?)value : (string?)DefaultOf(node, key);
        return policy switch
        {
            "SucceedOnOne" or "FailOnOne" => ParallelThreshold.One,
            "SucceedOnAll" or "FailOnAll" => ParallelThreshold.All,
            _ => throw new InvalidOperationException($"Port '{node.Id}.{key}' has unknown policy '{policy}'."),
        };
    }

    static Func<BehaviorContext, double> Number(CaiNode node, string key)
    {
        double fallback = DefaultNumber(node, key);
        if (!node.Ports.TryGetValue(key, out JToken? value)) return _ => fallback;
        if (value?.Type == JTokenType.Integer || value?.Type == JTokenType.Float) { double number = (double)value!; return _ => number; }
        if (value?.Type == JTokenType.String && TryBinding((string?)value, out string parameter))
            return c => c.Parameters.TryGetValue(parameter, out object? raw) ? Convert.ToDouble(raw, CultureInfo.InvariantCulture) : fallback;
        throw new InvalidOperationException($"Port '{node.Id}.{key}' must be numeric or a behavior binding.");
    }

    static Func<BehaviorContext, int> Integer(CaiNode node, string key)
    {
        Func<BehaviorContext, double> number = Number(node, key);
        return c => checked((int)number(c));
    }

    /// <summary>NativeAction's action port. Validation already limits the value to the catalog enum; this only maps it.</summary>
    static nel.NAI.TYPE NativeActionType(CaiNode node)
    {
        string name = node.Ports.TryGetValue("action", out JToken? value) ? (string?)value ?? string.Empty : (string?)DefaultOf(node, "action") ?? string.Empty;
        if (!Enum.TryParse(name, out nel.NAI.TYPE type)) throw new InvalidOperationException($"Port '{node.Id}.action' has unknown action '{name}'.");
        return type;
    }

    static bool Boolean(CaiNode node, string key)
    {
        if (node.Ports.TryGetValue(key, out JToken? value))
        {
            if (value?.Type == JTokenType.Boolean) return (bool)value;
            throw new InvalidOperationException($"Port '{node.Id}.{key}' must be true or false.");
        }
        if (DefaultOf(node, key) is bool fallback) return fallback;
        throw new InvalidOperationException($"Port '{node.Type}.{key}' has no default value.");
    }

    static string String(CaiNode node, string key)
    {
        if (!node.Ports.TryGetValue(key, out JToken? value) || value?.Type != JTokenType.String)
            throw new InvalidOperationException($"Port '{node.Id}.{key}' must be a string.");
        return (string)value!;
    }

    static bool TryBinding(string? value, out string key)
    {
        const string prefix = "{behavior.";
        if (value != null && value.StartsWith(prefix, StringComparison.Ordinal) && value.EndsWith("}", StringComparison.Ordinal))
        {
            key = value.Substring(prefix.Length, value.Length - prefix.Length - 1);
            return key.Length > 0;
        }
        key = string.Empty;
        return false;
    }

    static Func<BehaviorContext, NodeStatus> TargetInRangeTick(Func<BehaviorContext, double> range)
        => c =>
        {
            M2Attackable? target = c.Actor.Target;
            if (target == null) return NodeStatus.Failure;
            return BehaviorGeometry.WithinRange(c.Actor, target, Math.Max(0, range(c))) ? NodeStatus.Success : NodeStatus.Failure;
        };

    static NodeStatus FaceTarget(BehaviorContext context)
    {
        M2Attackable? target = context.Actor.Target;
        if (target == null) return NodeStatus.Failure;
        context.Actor.SetFacing(target.x >= context.Actor.X ? GameFacing.Right : GameFacing.Left);
        return NodeStatus.Success;
    }
}

internal sealed class BehaviorRuntime
{
    readonly BehaviorNode root;
    readonly BehaviorContext context;
    readonly Dictionary<string, string> parameterTypes;
    /// <summary>Effective default table (as resolved by <see cref="BehaviorRepository"/>); a null value means no declared default.</summary>
    readonly Dictionary<string, object?> defaults;
    /// <param name="behavior">The compiled behavior.</param>
    /// <param name="actor">The actor the behavior is attached to.</param>
    /// <param name="parameters">Current parameter values (defaults plus overrides); the runtime reads and writes this table directly.</param>
    /// <param name="parameterTypes">Effective type table: parameters of this behavior merged with those of referenced behaviors.</param>
    /// <param name="defaults">Effective default table; a <c>null</c> value means no declared default.</param>
    internal BehaviorRuntime(CompiledBehavior behavior, AIActor actor, Dictionary<string, object?> parameters,
        Dictionary<string, string> parameterTypes, Dictionary<string, object?> defaults)
    {
        BehaviorId = behavior.Id;
        Parameters = parameters;
        this.parameterTypes = parameterTypes;
        this.defaults = defaults;
        root = behavior.CreateRoot(expanded: false);
        context = new BehaviorContext(actor, parameters, HashCode.Combine(behavior.Id, actor.Key ?? string.Empty));
    }
    internal string BehaviorId { get; }
    internal Dictionary<string, object?> Parameters { get; }
    internal BehaviorNode Root => root;
    /// <summary>Number of Ticks run. A node whose LastTickIndex equals it ran in the latest Tick.</summary>
    internal long TickIndex => context.TickIndex;
    internal NodeStatus Tick(float deltaTime)
    {
        context.Time += Math.Max(0, deltaTime);
        context.TickIndex++;
        return root.Tick(context);
    }
    internal void Abort(AbortReason reason) => root.Abort(context, reason);
    internal bool TrySetParameter<T>(string key, T value)
    {
        if (string.IsNullOrWhiteSpace(key) || !parameterTypes.TryGetValue(key, out string type) || !BehaviorValues.Matches(type, value)) return false;
        Parameters[key] = value;
        return true;
    }
    /// <summary>
    /// Reverts the parameter to the behavior's declared default. Without a declared default it is removed and nodes use the node catalog default. Returns false if the key is not in the table.
    /// </summary>
    internal bool TryRemoveParameter(string key)
    {
        if (!Parameters.ContainsKey(key)) return false;
        if (defaults.TryGetValue(key, out object? value) && value != null) Parameters[key] = value;
        else Parameters.Remove(key);
        return true;
    }
}
