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
    /// <summary>本文件声明的参数默认值，不含被引用行为的。有效值见 <see cref="BehaviorRepository"/>。</summary>
    internal Dictionary<string, object?> Defaults { get; }
    /// <summary>本文件声明的参数类型，不含被引用行为的。</summary>
    internal Dictionary<string, string> ParameterTypes { get; }
    /// <summary>SubTree 直接引用的行为 id。</summary>
    internal IReadOnlyList<string> References { get; }

    /// <summary>
    /// 编译主树得到根节点。被引用的行为在这里才去 <see cref="BehaviorRepository"/> 里找，因为加载顺序不定。
    /// <paramref name="expanded"/> 为真表示作为别的行为的 SubTree 被展开，节点 id 带 "行为id/" 前缀。
    /// </summary>
    internal BehaviorNode CreateRoot(bool expanded)
        => BehaviorRepository.WithCreating(Id, () => BehaviorCompiler.CompileTree(Trees[MainTree], expanded ? Id + "/" : string.Empty));
}

internal static class BehaviorCompiler
{
    /// <summary>内置目录。编译时用于校验，并提供缺省端口值。只读。</summary>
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

    /// <param name="tree">要编译的树。</param>
    /// <param name="nodePrefix">展开时为 "行为id/"，否则为空串。</param>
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
            // SubTree 返回的是被引用行为的根节点，保留它自己的 TypeName。
            if (node.Type != "SubTree") compiled.TypeName = node.Type;
            return compiled;
        }
        return CompileNode(tree.Root);
    }

    /// <summary>节点类型在目录中定义的端口缺省值；目录中没有该端口时为 null。</summary>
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

    /// <summary>WeightedSelector 的 weights。缺省为 null，表示等权。校验保证它是非负数组且长度等于子节点数。</summary>
    static double[]? Weights(CaiNode node)
    {
        if (!node.Ports.TryGetValue("weights", out JToken? value)) return null;
        if (value is not JArray items) throw new InvalidOperationException($"Port '{node.Id}.weights' must be an array.");
        return items.Select(x => (double)x).ToArray();
    }

    /// <summary>Parallel 的策略端口。SucceedOnOne 与 FailOnOne 映射为 One，SucceedOnAll 与 FailOnAll 映射为 All。</summary>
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

    /// <summary>NativeAction 的 action 端口。值已由校验限定在目录的枚举内，这里只做映射。</summary>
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
    /// <summary>有效默认值表（<see cref="BehaviorRepository"/> 解析的结果）；值为 null 表示没有声明默认值。</summary>
    readonly Dictionary<string, object?> defaults;
    /// <param name="behavior">编译好的行为。</param>
    /// <param name="actor">行为挂在的 actor。</param>
    /// <param name="parameters">参数当前值表（默认值加上覆盖），运行时直接读写这张表。</param>
    /// <param name="parameterTypes">有效类型表：本行为与被引用行为的参数合并结果。</param>
    /// <param name="defaults">有效默认值表，值为 <c>null</c> 表示没有声明默认值。</param>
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
    /// <summary>已执行的 Tick 次数。节点的 LastTickIndex 等于它时，说明节点在最近一次 Tick 中执行过。</summary>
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
    /// 参数恢复为行为声明的默认值。没有声明默认值的删掉，节点改用节点目录的默认值。键不在表里时返回 false。
    /// </summary>
    internal bool TryRemoveParameter(string key)
    {
        if (!Parameters.ContainsKey(key)) return false;
        if (defaults.TryGetValue(key, out object? value) && value != null) Parameters[key] = value;
        else Parameters.Remove(key);
        return true;
    }
}
