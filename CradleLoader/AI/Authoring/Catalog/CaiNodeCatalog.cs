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

/// <summary>节点来源。<see cref="Vanilla"/> 表示模仿原版敌人或 NPC 的动作，编辑器会标注。</summary>
public enum CaiNodeOrigin
{
    Core,
    Vanilla,
    Mod,
}

/// <summary>目录中的一种节点。<see cref="Kind"/> 是大类，<see cref="Group"/> 是编辑器里的细分组。</summary>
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

    /// <summary>细分组：Flow、Timing、Random、Target、Movement、Combat、Utility、Tree、Vanilla。只用于分组显示。</summary>
    public string Group { get; set; } = string.Empty;

    /// <summary>一行英文说明，编辑器界面显示。</summary>
    public string Description { get; set; } = string.Empty;

    public CaiNodeOrigin Origin { get; set; } = CaiNodeOrigin.Core;

    /// <summary>补充说明。Vanilla 节点在这里写明对应的原版行为。</summary>
    public string Notes { get; set; } = string.Empty;

    public IReadOnlyList<CaiPortDescriptor> Ports { get; }

    public bool TryGetPort(string name, out CaiPortDescriptor port)
    {
        foreach (CaiPortDescriptor candidate in Ports)
        {
            if (candidate.Name == name)
            {
                port = candidate;
                return true;
            }
        }

        port = null!;
        return false;
    }
}

/// <summary>节点的一个端口。</summary>
public sealed class CaiPortDescriptor
{
    public CaiPortDescriptor(string name, string type, bool required = false)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Type = type ?? throw new ArgumentNullException(nameof(type));
        Required = required;
    }

    public string Name { get; }

    /// <summary>
    /// 取值类型：string、boolean、integer、number。标量可写成 <c>{behavior.键}</c> 绑定。
    /// number[] 是数字数组，不接受绑定。
    /// </summary>
    public string Type { get; }

    public bool Required { get; }

    /// <summary>一行英文说明。</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// 编辑器新建节点时填入的默认值，类型与 <see cref="Type"/> 对应（double、int、string、bool）。
    /// 为 null 表示没有默认值。可选端口缺省时用它。数值端口必须有默认值：编译时总会读取（绑定的参数取不到时用它兜底），没有就抛异常。
    /// </summary>
    public object? DefaultValue { get; set; }

    /// <summary>数值下限（含）。越界报 CAI0217 警告。只适用于标量数值端口。</summary>
    public double? Minimum { get; set; }

    /// <summary>数值上限（含）。规则同 <see cref="Minimum"/>。</summary>
    public double? Maximum { get; set; }

    /// <summary>非空时端口只能取其中一个字符串（CAI0218），且不接受绑定。</summary>
    public IReadOnlyList<string> EnumValues { get; set; } = Array.Empty<string>();

    /// <summary>PerChild 为真时数组长度必须等于子节点数（CAI0219），第 i 项对应第 i 个子节点。只用于 number[]。</summary>
    public bool PerChild { get; set; }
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

    /// <summary>内置节点目录。每次调用返回新实例。</summary>
    public static CaiNodeCatalog CreateBuiltIn()
    {
        var catalog = new CaiNodeCatalog();

        catalog.Register(new CaiNodeDescriptor("Sequence", "Sequence", CaiNodeKind.Composite)
        {
            Group = "Flow",
            Description = "Runs children in order. Succeeds when all succeed; fails at the first failure.",
            Notes = "Running resumes at the child that returned Running.",
        });
        catalog.Register(new CaiNodeDescriptor("Fallback", "Fallback", CaiNodeKind.Composite)
        {
            Group = "Flow",
            Description = "Runs children in order until one succeeds. Fails when all fail.",
            Notes = "Running resumes at the child that returned Running.",
        });
        catalog.Register(new CaiNodeDescriptor("ReactiveSequence", "Reactive Sequence", CaiNodeKind.Composite)
        {
            Group = "Flow",
            Description = "Like Sequence, but restarts from the first child every tick. A later child that was Running is aborted when an earlier child fails or is Running.",
            Notes = "Use for conditions that must hold for the whole run, such as a target check before an action.",
        });
        catalog.Register(new CaiNodeDescriptor("ReactiveFallback", "Reactive Fallback", CaiNodeKind.Composite)
        {
            Group = "Flow",
            Description = "Like Fallback, but restarts from the first child every tick. A later child that was Running is aborted when an earlier child succeeds or is Running.",
        });
        catalog.Register(new CaiNodeDescriptor("Parallel", "Parallel", CaiNodeKind.Composite,
            new CaiPortDescriptor("successPolicy", "string")
            {
                Description = "SucceedOnAll: every child succeeds. SucceedOnOne: any child succeeds.",
                DefaultValue = "SucceedOnAll",
                EnumValues = new[] { "SucceedOnAll", "SucceedOnOne" },
            },
            new CaiPortDescriptor("failurePolicy", "string")
            {
                Description = "FailOnOne: any child fails. FailOnAll: every child fails.",
                DefaultValue = "FailOnOne",
                EnumValues = new[] { "FailOnOne", "FailOnAll" },
            })
        {
            Group = "Flow",
            Description = "Ticks every unfinished child each tick. The policies decide when it finishes; unfinished children are then aborted.",
            Notes = "A finished child keeps its result until the Parallel finishes. Defaults: SucceedOnAll, FailOnOne.",
        });
        catalog.Register(new CaiNodeDescriptor("WeightedSelector", "Weighted Selector", CaiNodeKind.Composite,
            new CaiPortDescriptor("weights", "number[]")
            {
                Description = "Weight of each child, in child order. Entries must be >= 0 with a positive sum. Omit for equal weights.",
                PerChild = true,
            })
        {
            Group = "Random",
            Description = "Picks one child per run, with probability proportional to its weight. Keeps the pick until it finishes.",
            Notes = "A weight of 0 means the child is never picked.",
        });
        catalog.Register(new CaiNodeDescriptor("Inverter", "Inverter", CaiNodeKind.Decorator)
        {
            Group = "Flow",
            Description = "Swaps Success and Failure from its child. Running is passed through.",
        });
        catalog.Register(new CaiNodeDescriptor("Succeeder", "Succeeder", CaiNodeKind.Decorator)
        {
            Group = "Flow",
            Description = "Turns a Failure from its child into Success. Running and Success are passed through.",
        });
        catalog.Register(new CaiNodeDescriptor("Cooldown", "Cooldown", CaiNodeKind.Decorator,
            new CaiPortDescriptor("seconds", "number", true)
            {
                Description = "Cooldown length in seconds.",
                DefaultValue = 1d,
                Minimum = 0,
            })
        {
            Group = "Timing",
            Description = "Fails for `seconds` after the child finishes, without running it.",
            Notes = "The cooldown starts when the child returns Success or Failure.",
        });
        catalog.Register(new CaiNodeDescriptor("Timeout", "Timeout", CaiNodeKind.Decorator,
            new CaiPortDescriptor("seconds", "number", true)
            {
                Description = "Time limit in seconds.",
                DefaultValue = 5d,
                Minimum = 0,
            })
        {
            Group = "Timing",
            Description = "Aborts the child and fails if it is still Running after `seconds`.",
        });
        catalog.Register(new CaiNodeDescriptor("Repeat", "Repeat", CaiNodeKind.Decorator,
            new CaiPortDescriptor("count", "integer")
            {
                Description = "Number of runs; -1 repeats until the child fails.",
                DefaultValue = -1,
                Minimum = -1,
            })
        {
            Group = "Flow",
            Description = "Runs the child `count` times in a row. A child Failure fails the Repeat.",
            Notes = "count 0 succeeds without running the child.",
        });
        catalog.Register(new CaiNodeDescriptor("Chance", "Chance", CaiNodeKind.Decorator,
            new CaiPortDescriptor("probability", "number", true)
            {
                Description = "Chance to run the child, from 0 to 1.",
                DefaultValue = 0.5d,
                Minimum = 0,
                Maximum = 1,
            })
        {
            Group = "Random",
            Description = "Rolls `probability` when it starts. On a miss it fails without running the child.",
        });
        catalog.Register(new CaiNodeDescriptor("SubTree", "SubTree", CaiNodeKind.SubTree,
            new CaiPortDescriptor("behavior", "string", true)
            {
                Description = "Id of another behavior (.cai), e.g. cl.helper_combat. Not this behavior itself.",
            })
        {
            Group = "Tree",
            Description = "Runs another behavior's tree here. Its parameters use this behavior's value when this behavior declares the same name, otherwise their own defaults.",
            Notes = "A behavior cannot run itself, directly or through other behaviors.",
        });

        catalog.Register(new CaiNodeDescriptor("AlwaysSuccess", "Always Success", CaiNodeKind.Action)
        {
            Group = "Utility",
            Description = "Returns Success every tick.",
        });
        catalog.Register(new CaiNodeDescriptor("AlwaysFailure", "Always Failure", CaiNodeKind.Action)
        {
            Group = "Utility",
            Description = "Returns Failure every tick.",
        });
        catalog.Register(new CaiNodeDescriptor("HasTarget", "Has Target", CaiNodeKind.Condition)
        {
            Group = "Target",
            Description = "Succeeds when the actor has a target.",
        });
        catalog.Register(new CaiNodeDescriptor("ClearTarget", "Clear Target", CaiNodeKind.Action)
        {
            Group = "Target",
            Description = "Clears the actor's target. Always Success.",
        });
        catalog.Register(new CaiNodeDescriptor("TargetInRange", "Target In Range", CaiNodeKind.Condition,
            new CaiPortDescriptor("range", "number", true)
            {
                Description = "Maximum straight-line distance to the target.",
                DefaultValue = 1d,
                Minimum = 0,
            })
        {
            Group = "Target",
            Description = "Succeeds when the target is within `range`. Fails without a target.",
        });
        catalog.Register(new CaiNodeDescriptor("FaceTarget", "Face Target", CaiNodeKind.Action)
        {
            Group = "Movement",
            Description = "Turns the actor toward the target. Fails without a target.",
        });
        catalog.Register(new CaiNodeDescriptor("MoveToTarget", "Move To Target", CaiNodeKind.Action,
            new CaiPortDescriptor("speed", "number", true)
            {
                Description = "Horizontal walking speed.",
                DefaultValue = 0.08d,
                Minimum = 0,
            },
            new CaiPortDescriptor("stopDistance", "number", true)
            {
                Description = "Stop when this close to the target.",
                DefaultValue = 1d,
                Minimum = 0,
            })
        {
            Group = "Movement",
            Description = "Walks toward the target at `speed` until within `stopDistance`.",
            Notes = "Sets horizontal velocity only. Stops the actor when aborted. Fails without a target.",
        });
        catalog.Register(new CaiNodeDescriptor("AttackTarget", "Attack Target", CaiNodeKind.Action,
            new CaiPortDescriptor("range", "number", true)
            {
                Description = "Maximum distance for a hit.",
                DefaultValue = 1d,
                Minimum = 0,
            },
            new CaiPortDescriptor("damage", "integer", true)
            {
                Description = "HP damage per hit.",
                DefaultValue = 1,
                Minimum = 0,
            },
            new CaiPortDescriptor("cooldown", "number", true)
            {
                Description = "Seconds between hits.",
                DefaultValue = 0.5d,
                Minimum = 0,
            })
        {
            Group = "Combat",
            Description = "Deals `damage` to the target every `cooldown` seconds while it is within `range`.",
            Notes = "Hits through the game attack path with a small knockback toward the target and a hit reaction. Fails when out of range. Succeeds once the target dies.",
        });
        catalog.Register(new CaiNodeDescriptor("CastMagic", "Cast Magic", CaiNodeKind.Action,
            new CaiPortDescriptor("magic", "string", true)
            {
                Description = "Id of a CradleLoader custom magic (.cmagic).",
                DefaultValue = "",
            },
            new CaiPortDescriptor("waitFinish", "boolean", true)
            {
                Description = "Keep Running until the magic has ended.",
                DefaultValue = false,
            })
        {
            Group = "Combat",
            Description = "Casts a custom magic at once, aimed at the target (or straight ahead without one).",
            Notes = "No chanting and no mana cost. Works for vanilla enemies and .cnpc bodies; fails for vanilla NPCs, unknown magic or a dead caster. Aborting does not cancel a magic that is already flying.",
        });
        catalog.Register(new CaiNodeDescriptor("Wait", "Wait", CaiNodeKind.Action,
            new CaiPortDescriptor("seconds", "number", true)
            {
                Description = "Seconds to wait.",
                DefaultValue = 1d,
                Minimum = 0,
            })
        {
            Group = "Timing",
            Description = "Runs for `seconds`, then succeeds.",
        });

        catalog.Register(new CaiNodeDescriptor("NativeAction", "Vanilla Action", CaiNodeKind.Action,
            new CaiPortDescriptor("action", "string", true)
            {
                Description = "Vanilla action type. Which actions an enemy supports differs per enemy.",
                DefaultValue = "PUNCH",
                EnumValues = new[]
                {
                    "PUNCH", "PUNCH_0", "PUNCH_1", "PUNCH_2", "PUNCH_WEED", "MAG", "MAG_0", "MAG_1", "MAG_2",
                    "GUARD", "GUARD_0", "GUARD_1", "GUARD_2", "BACKSTEP", "WARP", "GAZE", "WAIT", "APPEAL_0",
                    "AWAKE", "SLEEP", "WALK_TO_WEED",
                },
            },
            new CaiPortDescriptor("priority", "integer", true)
            {
                Description = "Ticket priority. A higher value clears the enemy's lower-priority vanilla tickets.",
                DefaultValue = 10,
            },
            new CaiPortDescriptor("waitRecovery", "boolean", true)
            {
                Description = "Keep Running until the recovery delay after the action has ended.",
                DefaultValue = true,
            })
        {
            Group = "Vanilla",
            Origin = CaiNodeOrigin.Vanilla,
            Description = "Vanilla: runs one of the enemy's own actions through the game's ticket system. Animation, hit checks and damage are the enemy's.",
            Notes = "Vanilla: fails if the enemy does not support the action or the host is not an enemy (NPC bodies always fail).",
        });
        catalog.Register(new CaiNodeDescriptor("NativeMoveTo", "Vanilla Move To Target", CaiNodeKind.Action,
            new CaiPortDescriptor("stopDistance", "number", true)
            {
                Description = "Stop when this close to the target.",
                DefaultValue = 1d,
                Minimum = 0,
            })
        {
            Group = "Vanilla",
            Origin = CaiNodeOrigin.Vanilla,
            Description = "Vanilla: walks toward the target with the enemy's own pathing and jumps. Succeeds on arrival or when the vanilla move ends.",
            Notes = "Vanilla: fails without a target or when the enemy refuses the move. Aborting stops the vanilla move.",
        });
        catalog.Register(new CaiNodeDescriptor("NativeFindTarget", "Vanilla Find Target", CaiNodeKind.Action)
        {
            Group = "Vanilla",
            Origin = CaiNodeOrigin.Vanilla,
            Description = "Vanilla: searches for the player with the enemy's own search and sets it as the target. Fails if none is found.",
            Notes = "Vanilla: uses the enemy's NAI player search (FD_SearchPlayer). Fails for NPC bodies.",
        });

        return catalog;
    }
}
