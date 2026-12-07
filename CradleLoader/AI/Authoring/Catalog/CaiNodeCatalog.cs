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

/// <summary>Where a node comes from. <see cref="Vanilla"/> means it imitates an action of vanilla enemies or NPCs; the editor marks it.</summary>
public enum CaiNodeOrigin
{
    Core,
    Vanilla,
    Mod,
}

/// <summary>One kind of node in the catalog. <see cref="Kind"/> is the broad category and <see cref="Group"/> the finer group in the editor.</summary>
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

    /// <summary>Finer group: Flow, Timing, Random, Target, Movement, Combat, Utility, Tree, Vanilla. Used only for grouping in the display.</summary>
    public string Group { get; set; } = string.Empty;

    /// <summary>One-line English description shown in the editor.</summary>
    public string Description { get; set; } = string.Empty;

    public CaiNodeOrigin Origin { get; set; } = CaiNodeOrigin.Core;

    /// <summary>Additional notes. Vanilla nodes name the corresponding vanilla behavior here.</summary>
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

/// <summary>One port of a node.</summary>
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
    /// Value type: string, boolean, integer, number. Scalars can be bound by writing <c>{behavior.key}</c>.
    /// number[] is an array of numbers and does not accept bindings.
    /// </summary>
    public string Type { get; }

    public bool Required { get; }

    /// <summary>One-line English description.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Default value filled in when the editor creates the node; its type matches <see cref="Type"/> (double, int, string, bool).
    /// null means no default. Used when an optional port is omitted. Numeric ports must have a default: compilation always reads it (as the fallback when a bound parameter is unavailable) and throws without one.
    /// </summary>
    public object? DefaultValue { get; set; }

    /// <summary>Minimum value (inclusive). Out of range gives a CAI0217 warning. Applies only to scalar numeric ports.</summary>
    public double? Minimum { get; set; }

    /// <summary>Maximum value (inclusive). Same rules as <see cref="Minimum"/>.</summary>
    public double? Maximum { get; set; }

    /// <summary>When not empty, the port can only take one of these strings (CAI0218) and does not accept bindings.</summary>
    public IReadOnlyList<string> EnumValues { get; set; } = Array.Empty<string>();

    /// <summary>When PerChild is true the array length must equal the number of children (CAI0219); item i belongs to child i. Only for number[].</summary>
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

    /// <summary>Built-in node catalog. Each call returns a new instance.</summary>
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
