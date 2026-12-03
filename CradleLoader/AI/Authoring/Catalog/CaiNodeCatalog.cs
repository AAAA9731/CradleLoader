#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace CradleLoader.AI.Authoring;

public enum CaiNodeKind
{
    Composite,
    Decorator,
    Action,
    Condition,
    SubTree,
}

public sealed class CaiNodeDescriptor
{
    public CaiNodeDescriptor(string type, string displayName, CaiNodeKind kind, params CaiPortDescriptor[] ports)
    {
        Type = type ?? throw new ArgumentNullException(nameof(type));
        DisplayName = displayName ?? type;
        Kind = kind;
        Ports = ports ?? Array.Empty<CaiPortDescriptor>();
    }

    public string Type { get; }
    public string DisplayName { get; }
    public CaiNodeKind Kind { get; }
    public IReadOnlyList<CaiPortDescriptor> Ports { get; }
}

public sealed class CaiPortDescriptor
{
    public CaiPortDescriptor(string name, string type, bool required = false)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Type = type ?? throw new ArgumentNullException(nameof(type));
        Required = required;
    }

    public string Name { get; }
    public string Type { get; }
    public bool Required { get; }
}

public sealed class CaiNodeCatalog
{
    readonly Dictionary<string, CaiNodeDescriptor> descriptors =
        new Dictionary<string, CaiNodeDescriptor>(StringComparer.Ordinal);

    public IEnumerable<CaiNodeDescriptor> Descriptors => descriptors.Values.OrderBy(x => x.Type, StringComparer.Ordinal);

    public CaiNodeCatalog Register(CaiNodeDescriptor descriptor)
    {
        if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
        descriptors[descriptor.Type] = descriptor;
        return this;
    }

    public bool TryGet(string type, out CaiNodeDescriptor descriptor)
        => descriptors.TryGetValue(type ?? string.Empty, out descriptor!);

    public static CaiNodeCatalog CreateBuiltIn()
    {
        var catalog = new CaiNodeCatalog();
        catalog.Register(new CaiNodeDescriptor("Sequence", "Sequence", CaiNodeKind.Composite));
        catalog.Register(new CaiNodeDescriptor("Fallback", "Fallback", CaiNodeKind.Composite));
        catalog.Register(new CaiNodeDescriptor("ReactiveSequence", "Reactive Sequence", CaiNodeKind.Composite));
        catalog.Register(new CaiNodeDescriptor("ReactiveFallback", "Reactive Fallback", CaiNodeKind.Composite));
        catalog.Register(new CaiNodeDescriptor("Parallel", "Parallel", CaiNodeKind.Composite));
        catalog.Register(new CaiNodeDescriptor("WeightedSelector", "Weighted Selector", CaiNodeKind.Composite));
        catalog.Register(new CaiNodeDescriptor("Inverter", "Inverter", CaiNodeKind.Decorator));
        catalog.Register(new CaiNodeDescriptor("Succeeder", "Succeeder", CaiNodeKind.Decorator));
        catalog.Register(new CaiNodeDescriptor("Cooldown", "Cooldown", CaiNodeKind.Decorator,
            new CaiPortDescriptor("seconds", "number", true)));
        catalog.Register(new CaiNodeDescriptor("Timeout", "Timeout", CaiNodeKind.Decorator,
            new CaiPortDescriptor("seconds", "number", true)));
        catalog.Register(new CaiNodeDescriptor("Repeat", "Repeat", CaiNodeKind.Decorator,
            new CaiPortDescriptor("count", "integer")));
        catalog.Register(new CaiNodeDescriptor("Chance", "Chance", CaiNodeKind.Decorator,
            new CaiPortDescriptor("probability", "number", true)));
        catalog.Register(new CaiNodeDescriptor("SubTree", "SubTree", CaiNodeKind.SubTree,
            new CaiPortDescriptor("tree", "string", true)));
        catalog.Register(new CaiNodeDescriptor("AlwaysSuccess", "Always Success", CaiNodeKind.Action));
        catalog.Register(new CaiNodeDescriptor("AlwaysFailure", "Always Failure", CaiNodeKind.Action));
        catalog.Register(new CaiNodeDescriptor("HasTarget", "Has Target", CaiNodeKind.Condition));
        catalog.Register(new CaiNodeDescriptor("ClearTarget", "Clear Target", CaiNodeKind.Action));
        catalog.Register(new CaiNodeDescriptor("TargetInRange", "Target In Range", CaiNodeKind.Condition,
            new CaiPortDescriptor("range", "number", true)));
        catalog.Register(new CaiNodeDescriptor("FaceTarget", "Face Target", CaiNodeKind.Action));
        catalog.Register(new CaiNodeDescriptor("MoveToTarget", "Move To Target", CaiNodeKind.Action,
            new CaiPortDescriptor("speed", "number", true),
            new CaiPortDescriptor("stopDistance", "number", true)));
        catalog.Register(new CaiNodeDescriptor("AttackTarget", "Attack Target", CaiNodeKind.Action,
            new CaiPortDescriptor("range", "number", true),
            new CaiPortDescriptor("damage", "integer", true),
            new CaiPortDescriptor("cooldown", "number", true)));
        catalog.Register(new CaiNodeDescriptor("Wait", "Wait", CaiNodeKind.Action,
            new CaiPortDescriptor("seconds", "number", true)));
        return catalog;
    }
}
