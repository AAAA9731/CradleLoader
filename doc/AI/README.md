# AI behavior framework

CradleLoader.AI drives enemies and NPCs with behavior trees: attach to vanilla enemies, vanilla NPCs or NPCs created by mods, spawn new NPCs, replace the behavior of vanilla enemies and NPCs, and manage factions.

For factions and allied monsters see [Factions.md](Factions.md); for replacing vanilla behavior see [Replace.md](Replace.md).

## Behavior files (.cai)

### Sources and load order

| Source | Location |
| --- | --- |
| Built-in | `AI/Defaults/*.cai` embedded in the loader assembly; currently only `cl.helper_combat` |
| Config folder | `.cai` files under `BepInEx/config/CradleLoader/AI/trees/`, including subfolders |
| Mods | Embedded resources in mod assemblies whose resource name ends with `.cai`. In CradleToolkit this is the `AI Behavior (.cai)` item |

Registered in the order built-in, config folder, mods. A behavior id can be registered only once: the same id from a later source is reported as an error and skipped. For duplicate ids within the same mod assembly, the later one overrides the earlier. Each file in the config folder counts as its own source: when two files use the same id, the one loaded later is reported and skipped; when `ai reload` rereads the same file, the behaviors it registered before are replaced.

Each `.cai` is read once at startup. After changing a file in the config folder, type `ai reload` in the console to reread all of them, or `ai reload <file name>` to reread just that one (the file name can also be a path relative to the trees folder); SubTrees referencing it are updated too, with no game restart. Changes to `.cai` built into a mod dll still need a restart. Reload in the debug page only rebuilds the runtime from the in-memory version. After loading, SubTree references are checked: a referenced behavior that does not exist, or a reference that loops back to itself, is reported as an error.

### File format

```json
{
  "format": "cl.ai.behavior",
  "version": 1,
  "id": "mymod.chase",
  "mainTree": "main",
  "imports": [],
  "behaviorAttributes": {
    "speed": { "type": "number", "default": 0.08 },
    "attackRange": { "type": "number", "default": 1.2 },
    "damage": { "type": "integer", "default": 10 }
  },
  "trees": [
    {
      "id": "main",
      "root": "root",
      "nodes": [
        { "id": "root", "type": "ReactiveSequence", "ports": {}, "children": ["has_target", "face", "combat"] },
        { "id": "has_target", "type": "HasTarget", "ports": {}, "children": [] },
        { "id": "face", "type": "FaceTarget", "ports": {}, "children": [] },
        { "id": "combat", "type": "Fallback", "ports": {}, "children": ["attack", "approach"] },
        { "id": "attack", "type": "Sequence", "ports": {}, "children": ["in_range", "hit"] },
        { "id": "in_range", "type": "TargetInRange", "ports": { "range": "{behavior.attackRange}" }, "children": [] },
        { "id": "hit", "type": "AttackTarget", "ports": { "range": "{behavior.attackRange}", "damage": "{behavior.damage}", "cooldown": 0.6 }, "children": [] },
        { "id": "approach", "type": "MoveToTarget", "ports": { "speed": "{behavior.speed}", "stopDistance": "{behavior.attackRange}" }, "children": [] }
      ]
    }
  ]
}
```

- `format` is always `"cl.ai.behavior"`, `version` is `1`.
- `id` is the behavior id, non-empty. Other behaviors' SubTrees reference it by this.
- `mainTree` is the id of the main tree, default `"main"`.
- `imports` must be an empty array. Use `SubTree` to reference other behaviors.
- `behaviorAttributes` is the parameter table (the key keeps this name; it is not renamed along with the code). Each entry's `type` is `string`, `boolean`, `integer` or `number`, and `default` must match `type`.
- `trees` is an array of trees, each with `id`, `root` and `nodes`. A node has `id`, `type`, `ports` (object) and `children` (array of child node ids); `name` and `description` are optional.
- `editor` and `extensions` are the editor's layout and extension data and only affect the editor canvas.

Rules:

- Node ids are unique within the whole file. Every node except the root has exactly one parent; every node is reachable from the root; no cycles.
- A decorator node has exactly one child. Actions, conditions and SubTree have no children.
- Ports marked as required in the node catalog must be set; a port not in the catalog is an error.
- A port value is a literal of the declared type, or a binding of the form `"{behavior.paramName}"` (see "Limitations" for where it applies).
- Parameters passed to `AttachBehavior` override `default`; a type mismatch makes the attach fail.

`cl.helper_combat` (`AI/Defaults/helper_combat.cai`) is a complete example with the same structure that also uses vanilla nodes. The CradleToolkit VS editor (`AI Behavior (.cai)` item) edits these files as node graphs.

## Nodes

| Category | Node | Effect |
| --- | --- | --- |
| Composite | `Sequence` | Runs children in order; succeeds only if all succeed, fails on the first failure |
| Composite | `Fallback` | Runs children in order until one succeeds; fails only if all fail |
| Composite | `ReactiveSequence` | Like `Sequence`, but re-evaluates from the first child every time; if an earlier child fails or is running, a later running child is halted |
| Composite | `ReactiveFallback` | Like `Fallback`, re-evaluating from the first child every time |
| Composite | `Parallel` | Runs all unfinished children at the same time; `successPolicy` and `failurePolicy` decide when it ends (default SucceedOnAll, FailOnOne) |
| Composite | `WeightedSelector` | Picks one child at random by `weights` each time and runs it to completion |
| Composite | `SubTree` | Runs the main tree of another behavior; `behavior` is its id |
| Decorator | `Inverter` | Swaps the child's success and failure |
| Decorator | `Succeeder` | Turns the child's failure into success |
| Decorator | `Cooldown` | After the child finishes, fails immediately for `seconds` seconds |
| Decorator | `Timeout` | Halts the child and fails if it runs longer than `seconds` |
| Decorator | `Repeat` | Runs the child `count` times in a row; `-1` means until the child fails |
| Decorator | `Chance` | Rolls against `probability` at start; fails immediately on a miss |
| Action | `Wait` | Waits `seconds` seconds |
| Action | `AlwaysSuccess` / `AlwaysFailure` | Always returns success / failure |
| Action | `ClearTarget` | Clears the target |
| Action | `FaceTarget` | Turns toward the target |
| Action | `MoveToTarget` | Walks horizontally toward the target at `speed`, succeeds within `stopDistance`; only sets horizontal speed, does not jump |
| Action | `AttackTarget` | While the target is within `range`, deals `damage` HP through the hit flow every `cooldown` seconds; succeeds only when the target dies |
| Action | `CastMagic` | Immediately casts the `.cmagic` magic given by `magic`; see "Magic" |
| Condition | `HasTarget` | Succeeds when there is a target |
| Condition | `TargetInRange` | Succeeds when the target is within `range` |
| Vanilla | `NativeAction` | Makes the enemy perform a vanilla action (`action`, e.g. `PUNCH`), with vanilla animation and hit checks |
| Vanilla | `NativeMoveTo` | Walks toward the target with vanilla pathfinding and jumping |
| Vanilla | `NativeFindTarget` | Finds a target with vanilla search |

Vanilla nodes only work on vanilla enemies; all three fail when attached to an NPC. For a tree to drive a vanilla enemy's movement, jumping and attacks, it must use `NativeMoveTo` and `NativeAction`; `MoveToTarget` only sets horizontal speed, and `AttackTarget` does not play vanilla moves. `cl.helper_combat` puts the vanilla nodes first in a Fallback and the direct nodes after them, so non-enemy bodies fall through to the direct nodes.

## Ticking

- The tree ticks after the host's `runPre` for the frame has run (when a host subclass's `runPre` calls `base`, after the outermost one returns), advancing by the host's own TS (game frames) each time. Real time is not used: 1 second = 60 frames. Seconds in `Wait`, `Cooldown`, `Timeout` and the like are converted with this.
- In the following cases the tree does not tick and timers stop too; it resumes where it left off:
  - The game is paused (`Map2d.can_handle` is false);
  - During events: a script event is running, or the body's own move script is in effect;
  - During passive reactions: the enemy is not in its normal (STAND) state, i.e. being hit, stunned, etc.; the body is dead;
  - The host's TS is 0.
- When a behavior throws, the error is reported and the behavior is halted and disabled (`IsBehaviorEnabled` is false). The behavior stays attached; `SetBehaviorEnabled(true)` re-enables it.

## Entry API

`AIAPI` is in the `CradleLoader.AI` namespace.

### Spawning NPCs: `AIAPI.Npcs`

- `Spawn(definitionId, map, position, instanceKey?)`, `SpawnAtAnchor(definitionId, map, anchorKey, instanceKey?)`, `Spawn(NpcSpawnRequest)`: return an `AINpc`. On failure, log an error and return null.
- Can only spawn on the map that is currently writable. `instanceKey` is unique within a map and assigned automatically when omitted.
- `Find(instanceKey, map?)` and `GetAll(map?)` look up spawned NPCs.

`definitionId` is the `Id` of a `.cnpc`, or the built-in `custom.basic` (a square marker that can cast magic).

```csharp
using CradleLoader.AI;
using CradleLoader.API;
using UnityEngine;

AINpc? guard = AIAPI.Npcs.Spawn(
    NpcSpawnRequest.At("custom.basic", CLAPI.Game.World.CurrentMap, new Vector2(10f, 20f))
        .WithKey("guard_1")
        .WithBehavior("mymod.chase")
        .WithBehaviorParameter("speed", 0.05));
AINpc? same = AIAPI.Npcs.Find("guard_1");
```

`.cnpc` is XML with root element `<CNpc>` and no child elements. Create one with the `NPC (.cnpc)` item in CradleToolkit; registration code is generated on save. Double-click a `.cnpc` to edit it in a form. Attributes:

| Attribute | Meaning |
| --- | --- |
| `Id` | Definition id: ASCII, starts with a letter, followed by letters, digits, `_`, `.`, `:`, `-` |
| `CharacterResource` | `ClassName.FieldName`, pointing to a static `PxlsCharacterHandle` field; the type containing the field must be marked `[CLResourceFolder]` |
| `InitialPose` | Initial pose, default `stand` |
| `Width`, `Height` | Size (tiles), default 0.5 and 1 |
| `MaxHp`, `MaxMp` | Default 100 and 100; `MaxHp` must be positive |
| `HitType` | `None` (cannot be hit), `Player` or `Enemy`, default `None` |
| `Faction` | Default faction |
| `DefaultBehavior` | Behavior id attached automatically after spawning |

A `.cnpc` `Id` cannot be `custom.basic`, `citycaster.default`, `citycaster.td`, `noel.scripted` or `shadow.noel`.

### Attaching to vanilla enemies and NPCs: `AIAPI.Actors`

- `Attach(M2Attackable)`: vanilla enemies, and the bodies of `.cnpc` and `custom.basic`.
- `Attach(M2EventItem)`: vanilla NPCs. After attaching and enabling a behavior, the behavior tree takes over from the vanilla MovePat; MovePat commands from event scripts are blocked during this time, and the last command is replayed when the takeover stops.
- `Find(...)`, `GetAll(map?)`, `Detach(...)`. `Detach` restores the vanilla AI (enemies) or vanilla MovePat (NPCs).

```csharp
AIActor? actor = AIAPI.Actors.Attach(enemy);   // enemy is a NelEnemy
actor?.AttachBehavior("mymod.chase");
// ...
AIAPI.Actors.Detach(enemy);                    // restore vanilla AI
```

### AIActor

The `AINpc` returned by `AIAPI.Npcs` is a subclass of `AIActor`, with `InstanceKey`, `SetVisible` and `Despawn` in addition.

- `AttachBehavior(behaviorId, parameters?)`: attaches and enables a behavior, replacing the attached one. `parameters` are override values for parameters and are optional. Returns false if the behavior id is not found or a parameter type does not match. `DetachBehavior()` removes the behavior.
- `SetBehaviorEnabled(bool)`: disabling halts the currently running node; the behavior is kept.
- `SetTarget(M2Attackable)`: the target must be on the body's map, otherwise returns false. `ClearTarget()` clears it. `Target` returns the target while it is still on the map.
- `TryGetBehaviorParameter<T>(key, out T)`, `SetBehaviorParameter<T>(key, value)`. `RemoveBehaviorParameter(key)` removes the override: the parameter goes back to the default declared by the behavior; parameters with no declared default are removed from the parameter table, and nodes fall back to the node catalog defaults.
- `HitTarget(target, damage, burstVx, burstVy)`: only hits targets of hostile factions, through the vanilla hit flow; returns the HP actually deducted.
- `CastMagic(magicId)`: see "Magic".
- `SetVelocity(Vector2)`: in tiles per frame. Bodies with physics (such as vanilla enemies) only take the horizontal walking speed; `y` has no effect, and vertical motion is decided by gravity and jumping. Set it on every tick; pass 0 to stop.

`TryGetBehaviorParameter<T>` converts between numeric types: `number` and `integer` parameters can be read as `int`, `float`, `double`, etc.; `string` and `boolean` parameters must be read with the matching type.

```csharp
actor.SetBehaviorParameter("speed", 0.1);                  // stored as double
actor.SetTarget(CLAPI.Game.World.CurrentPlayer);
actor.HitTarget(target, 10, 0.1f, -0.05f);
actor.CastMagic("mymod.fireball");
actor.SetVelocity(new Vector2(0.08f, 0f));                 // bodies with physics only use x
```

### Replacement and factions

- `AIAPI.Replace`: lets a behavior tree take over vanilla enemies or vanilla NPCs; returns an `AIReplaceRule`, and `Dispose()` undoes it. See [Replace.md](Replace.md).
- `AIAPI.Factions` and `AIAPI.Allies`: the faction table, hostility, and allied monsters. See [Factions.md](Factions.md).

## Magic

- Bodies that can cast magic implement vanilla `M2MagicCaster`: vanilla enemies, and the bodies of `.cnpc` and `custom.basic`. Vanilla NPCs cannot cast: the `CastMagic` node fails and `AIActor.CastMagic` returns false.
- The `CastMagic` node and `AIActor.CastMagic` both cast immediately, with no chanting and no MP cost. They aim at the current target; with no target the body decides, and a `.cnpc` casts in the direction it faces.
- When the node's `waitFinish` is true, it succeeds only after the magic ends. When the node is halted, magic already cast is not taken back.
- Which side the magic hits is decided by faction. When the body has a faction (an override, the `.cnpc` `Faction`, or `neutral` for `custom.basic`), it is resolved by faction, consistent with `HitTarget`; the neutral faction hits no bodies. Without a faction, player-side bodies hit enemies, and vanilla enemies use their own `mg_hit`.
- `magic` is the `Id` of a `.cmagic`. For the magic itself see [Custom magic](../Magic/README.md).

## Debugging

The Debug window of the console has an "AI" page:

- Top: replacement rules (kind, target, behavior, registrant, priority, takeover count), plus the faction table and non-default hostility.
- The list of bodies on the current map; each row shows Key, Kind (Enemy, Custom NPC, Vanilla NPC), Source (Manual, or `Replace: <registrant>`), Behavior, State, HP and Target. State is Running, Disabled, `Paused: game` / `hit reaction` / `event`, or No behavior.
- Selecting a body shows its faction, position, velocity, facing, target and parameters (read-only). The mark before each behavior tree node is its latest result: R, S, F; highlighted nodes were run on the latest tick. Enemies also have a Native AI line showing whether the vanilla AI is suppressed by the behavior tree, whether it is awake, whom it targets, and the ticket it is running.
- Buttons: Enable / Disable, Detach, Reload, Clear target, Target player.

## Limitations

- `imports` is not supported. Each file has at most 256 trees and 10000 nodes.
- `.cai` files are read at startup; after changing files in the config folder, reread them with `ai reload` (see "Sources and load order"); ones built into a mod dll need a restart.
- `{behavior.x}` port bindings can only be used on numeric ports (`number`, `integer`), and `x` must be declared as `number` or `integer` in `behaviorAttributes`. Using one on another port, an undeclared name, or a wrong parameter type all fail validation with error CAI0221 (shown in the editor; in game this behavior fails to load).
- Vanilla nodes only work on vanilla enemies. Vanilla NPCs have no health: `Hp` and `Mp` are 0 and `IsAlive` is always true; they cannot cast magic either.
- `Npcs.Spawn` and `Allies.Spawn` can only spawn on the map that is currently writable.
- A faction id is 1 to 64 characters, only `a-z`, `0-9`, `_` and `.`.
