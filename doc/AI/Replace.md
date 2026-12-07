# Replacing vanilla enemies and NPCs

`AIAPI.Replace` lets behavior trees take over vanilla enemies or vanilla NPCs. Matched objects no longer make decisions through vanilla; the attached behavior does both the deciding and the acting.
The entry point is `CradleLoader.AI.AIAPI.Replace`; the returned `AIReplaceRule` is used to undo it.

## Replacing enemies

```csharp
using CradleLoader.AI;
using nel;

// Replace by ENEMYID
AIReplaceRule rule = AIAPI.Replace.Enemy(ENEMYID.SLIME_0, "mymod.bee_chase");

// Replace by predicate, only those at full HP
AIAPI.Replace.Enemy(e => e.is_alive && e.get_hp() == e.get_maxhp(), "mymod.bee_chase",
    new AIReplaceOptions { Priority = 5 });
```

- Attach timing: after `NelEnemy.appear(Map2d, NOD.BasicData)`. Vanilla `NAI` already exists at this point.
- Once a behavior is attached, vanilla `NAI.consider` no longer runs (suppressed by `Patch_NAI_Consider`). The vanilla ticket queue is still run by the game, and the behavior tree hands actions to vanilla through
  `NAI.AddTicket` and the like; see "Vanilla action nodes" below.
- When the behavior tree sets a target, it also writes `NAI.AimPr`, which vanilla tickets use for facing and pursuit.

## Replacing NPCs

```csharp
// Replace by map key and NPC key
AIAPI.Replace.Npc("map_key", "npc_key", "mymod.wander");

// Replace by predicate
AIAPI.Replace.Npc(item => item.key.StartsWith("guard_"), "mymod.guard");
```

- Attach timing: after `M2EventItem.appear(Map2d)`. Every vanilla NPC created by the event container goes through here, including wandering NPCs.
- On takeover, the vanilla `MovePat` is replaced with a pattern that does not move, and movement is controlled by the behavior tree (`AIActor.SetVelocity`: sets walking speed for bodies with physics, sets velocity directly for those without).
  During the takeover, `MovePat` commands from event scripts have no effect; the last blocked pattern is remembered and put back when the takeover ends.
- Vanilla NPCs have no health: `IsAlive` is always true, and `Hp` and `Mp` read 0.

## Registration options

Fields of `AIReplaceOptions`:

| Field | Default | Description |
|---|---|---|
| `Parameters` | null | Parameter overrides passed to the behavior (the ones declared in `behaviorAttributes` in the .cai), same as `parameters` of `AttachBehavior`. |
| `Priority` | 0 | When an object matches several rules, the higher priority wins. |
| `ApplyToExisting` | true | Takes effect immediately on objects already on the current map at registration. When false, only affects objects that appear later. |

When an object matches several rules with the same priority, the one registered later wins. Matching several rules (whether or not the priorities are equal) logs one warning.
Objects that already had a behavior attached manually with `AIAPI.Actors.Attach` are not subject to rules. When a manual attach happens after a replacement, the replacement's takeover is cleared.

## Undoing

```csharp
rule.Dispose();
```

On undo, the objects taken over by this rule have their behavior removed: enemies get vanilla `consider` back, NPCs get vanilla `MovePat` back.
The other rules still in effect then pick again for these objects. `AIAPI.Replace.Rules` lists the rules currently in effect.

Each rule records `Owner` (the registering mod's name), `Matched` (cumulative takeover count) and `IsDisposed`. The "Replace rules" block of the debug page shows the same information.

## Pause rules

The behavior tree does not tick in the following states, and vanilla handles the object as usual:

- Passive reactions: the enemy is not in its normal standing state (being hit, stunned, absorbing, OD active, summoning, etc.; vanilla `isNormalState()` is false), or is already dead. Vanilla handles these, and the behavior tree is paused meanwhile. Vanilla NPCs do not have this case.
- Event state: a script event is running, or the body's own move script is in effect.
- The map cannot be handled (`Map2d.can_handle` is false).

While paused, behavior tree timers do not advance; after resuming it continues where it left off.

## Vanilla action nodes

Vanilla action nodes (category "Vanilla"; their descriptions in the editor start with "Vanilla:") let the behavior tree reuse the enemy's own actions.
Animation, hit checks and damage are all vanilla; the node only decides when to start and when it counts as finished. These nodes fail when the host is not a vanilla enemy (an NPC).

| Node | Effect |
|---|---|
| `NativeAction` | Adds an `NAI.TYPE` action to the vanilla ticket queue. Ports `action`, `priority` (default 10), `waitRecovery` (default true). |
| `NativeMoveTo` | Pathfinds and jumps toward the target with vanilla `AddMoveTicketFor`; succeeds within `stopDistance`. |
| `NativeFindTarget` | Calls vanilla `NAI.FD_SearchPlayer` to find the player and sets it as the target when found. |

How `NativeAction` decides it is finished:

- After the ticket quits, if `waitRecovery` is true, it waits until the ticket is removed from the vanilla queue (vanilla `after_delay` has counted down, i.e. the recovery is over) before succeeding.
- Fails when the ticket reports `isError()`.
- If on the first check the ticket has already quit with `t` still 0 (vanilla did not run it), and the action is not `WAIT`, the enemy is considered not to support it, and the node fails.
- `BACKSTEP` uses `AddTicketBackStep(priority, 6, 15)`; fails when vanilla refuses to add it (returns null).

When halted, a ticket still being waited on is quit and removed by vanilla logic.

### Actions supported per enemy (0.30)

These are the actions implemented by `readTicket` of each enemy class in 0.30. 0.29 has not been checked one by one. For actions not in the table, `NativeAction` fails.

| Class | Supported NAI.TYPE |
|---|---|
| NelNBossSpider | APPEAL_0 BACKSTEP GAZE GUARD_1 GUARD_2 MAG MAG_0 MAG_1 MAG_2 PUNCH PUNCH_0 PUNCH_1 PUNCH_2 WAIT WALK WALK_TO_WEED |
| NelNBoss_Nusi | GAZE MAG MAG_0 PUNCH PUNCH_0 WAIT WARP |
| NelNEHome | BACKSTEP GAZE GUARD_0 GUARD_1 MAG_1 WAIT WALK |
| NelNEmpress | BACKSTEP GUARD GUARD_0 MAG MAG_0 PUNCH PUNCH_1 WAIT WALK |
| NelNFox | BACKSTEP GAZE GUARD MAG MAG_0 MAG_2 PUNCH_2 PUNCH_WEED WAIT WALK WALK_TO_WEED |
| NelNFrog | BACKSTEP GAZE PUNCH PUNCH_0 WAIT WALK WALK_TO_WEED |
| NelNGecko | BACKSTEP MAG PUNCH PUNCH_0 WAIT WALK |
| NelNGolem | GAZE GUARD_0 MAG PUNCH WAIT WALK |
| NelNGolemToy | WAIT WALK |
| NelNGolemToyMkb | GAZE GUARD PUNCH PUNCH_0 WAIT WALK |
| NelNGolemToyRainMaker | GAZE PUNCH WAIT |
| NelNHoneycomb | GUARD GUARD_0 MAG MAG_2 PUNCH WAIT WALK |
| NelNLaboMechBase | AWAKE SLEEP WALK |
| NelNLaboMechFly | GUARD_1 GUARD_2 WAIT WALK |
| NelNLeech | APPEAL_0 BACKSTEP GUARD GUARD_0 PUNCH PUNCH_2 PUNCH_WEED WAIT WALK |
| NelNLeechQueen | BACKSTEP GAZE GUARD PUNCH PUNCH_0 PUNCH_1 WAIT WALK |
| NelNMage | BACKSTEP GAZE MAG MAG_0 PUNCH_WEED WAIT WALK WALK_TO_WEED WARP |
| NelNMechGolem | GUARD GUARD_0 MAG MAG_1 WAIT WALK |
| NelNMimic | AWAKE BACKSTEP GUARD_2 MAG PUNCH PUNCH_0 PUNCH_2 WAIT WALK |
| NelNMush | GAZE GUARD MAG MAG_0 MAG_1 MAG_2 PUNCH PUNCH_WEED WAIT WALK WALK_TO_WEED |
| NelNNusiTentacle | BACKSTEP GUARD MAG PUNCH PUNCH_0 PUNCH_1 PUNCH_2 WAIT WARP |
| NelNPentapod | GAZE MAG MAG_0 PUNCH PUNCH_WEED WAIT WALK WALK_TO_WEED |
| NelNPentapodHead | GUARD MAG MAG_0 WAIT WALK |
| NelNPig | BACKSTEP GUARD MAG PUNCH PUNCH_0 PUNCH_1 PUNCH_WEED WAIT WALK WALK_TO_WEED |
| NelNPuppy | BACKSTEP GAZE MAG_0 PUNCH PUNCH_0 PUNCH_2 PUNCH_WEED WALK WALK_TO_WEED |
| NelNRamda | GAZE PUNCH PUNCH_WEED WAIT WALK WALK_TO_WEED |
| NelNRoaper | BACKSTEP GUARD GUARD_0 PUNCH PUNCH_0 PUNCH_1 PUNCH_WEED WAIT WALK |
| NelNSGWall | GAZE SLEEP WAIT WALK |
| NelNSlime | APPEAL_0 AWAKE BACKSTEP GAZE PUNCH PUNCH_0 PUNCH_1 PUNCH_2 PUNCH_WEED WALK WARP |
| NelNSnake | GAZE GUARD_0 GUARD_1 PUNCH PUNCH_0 PUNCH_1 PUNCH_WEED WAIT WALK |
| NelNSponge | GAZE MAG PUNCH WAIT WALK |
| NelNUni | GUARD MAG MAG_0 PUNCH_WEED WAIT WALK WALK_TO_WEED |
