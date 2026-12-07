# Factions, allied monsters and recoloring

`CradleLoader.AI.AIAPI.Factions` manages the faction table and hostility. `AIAPI.Allies` builds allied monsters on top of it: a vanilla enemy that helps the player fight enemies and does not hurt the player.

## Faction table

Built-in factions: `Factions.Player` (`"player"`), `Factions.Enemy` (`"enemy"`), `Factions.Neutral` (`"neutral"`).
Default relations: player and enemy are hostile, every other pair is neutral, and a faction is friendly with itself.

```csharp
using CradleLoader.AI;

AIAPI.Factions.Define("mymod.ally");                       // register; registering again is harmless
AIAPI.Factions.SetRelation(AIAPI.Factions.Player, "mymod.ally", AIFactionRelation.Friendly);
AIAPI.Factions.SetRelation(AIAPI.Factions.Enemy, "mymod.ally", AIFactionRelation.Hostile);

AIFactionRelation r = AIAPI.Factions.RelationOf("mymod.ally", AIAPI.Factions.Enemy); // Hostile
```

- A faction id is 1 to 64 characters, only lowercase letters, digits, underscores and dots.
- `SetRelation` is symmetric and both ids must be registered; an id's relation with itself is always `Friendly`, and passing the same id twice to `SetRelation` throws `ArgumentException`.
- `RelationOf` also works for unregistered ids, using the default rules.

### A body's faction

`AIAPI.Factions.Of(mover)` takes the value in this order:

1. Override: set by `AIAPI.Factions.Set`, `AIActor.SetFaction`, `NpcSpawnRequest.WithFaction`, or given by `Allies.Spawn`;
2. The default faction from the NPC provider (written in the `.cnpc`, or `neutral` for `custom.basic`);
3. Player-side bodies (`M2AttackableP`) are `player`;
4. Vanilla enemies (`NelEnemy`) are `enemy`;
5. Everything else is `neutral`.

`WithFaction` only checks the format of the faction id; a faction not registered (`Define`) is reported as an error at `Npcs.Spawn`, and no body is spawned.

```csharp
AIAPI.Factions.Set(enemy, "mymod.ally");   // override
AIAPI.Factions.Set(enemy, null);           // clear the override, back to deciding by type
```

Overrides are cleared automatically when the body's map closes. The player (`M2MoverPr`) persists across maps, so its override is not cleared by a map change; it is cleared when the body is destroyed.

## Where hostility applies

Factions affect the following places:

| Where | Rule |
|---|---|
| Behavior tree target selection | A vanilla enemy's `NativeFindTarget` node only picks targets hostile to it. For an enemy with a faction override, the vanilla search delegate is replaced with "find a hostile, living body", with the same perception as vanilla: only counted when awake, within perception distance and visible; the nearest is taken. Clearing the override restores the original search delegate. |
| Behavior tree attacks | The `AttackTarget` node and `AIActor.HitTarget` only hit hostile targets; otherwise they fail or return 0. |
| Vanilla rays | When at least one of the attacker or the target has a faction override and their relation is not hostile, the ray does not hit. It can only remove hits. |
| Vanilla enemy target selection | Vanilla enemies without an override also consider hostile bodies with an override (such as allied monsters) as candidates, compared with the player under the same perception rules. |
| Hit type and attacker | For bodies with an override, the vanilla PR and EN bits are converted from the faction; other bits are untouched (see below). |

**Limitation**: vanilla hit checks only have two sides, PR and EN, so factions can only remove hits, not add them. Two custom factions on the same side (for example `ally_a` and `ally_b`, both on the player's side)
cannot hit each other with vanilla rays even when set hostile, because vanilla's two-bit check already misses first; the behavior tree's `AttackTarget` and `AIActor.HitTarget` decide by the faction table and are not subject to this limitation.
Ray construction in vanilla attacks that does not go through `mg_hit` (calling `makeRay` directly, etc.) has not been checked one by one; whether factions apply to it needs confirming in game.

### Two-bit conversion

Vanilla's hit type (`getHitType`) and the attacker's faction bits (`NelEnemy.mg_hit`) are both the two bits `PR` (1) and `EN` (2):

- `PR` if and only if hostile to the vanilla enemy side; `EN` if and only if hostile to the player side.
- Hit type: bodies with the PR bit are hit by enemy-side rays, those with the EN bit by player-side rays. The PR branch of vanilla rays only accepts player-type bodies (`M2AttackableP`), so for any other body (such as a vanilla enemy with an overridden faction), as soon as one side can hit it, its hit type becomes EN; which side actually hits is decided by the faction veto (`can_hit`).
- Attacker: the PR bit of `mg_hit` makes its rays hit EN-type targets (enemies), the EN bit makes them hit PR-type targets (player side).
- Hit types with both bits 0 (such as `NONE`, meaning cannot be hit) stay unchanged; having a faction does not make them hittable.
- The faction bits of magic (`CastMagic`) work like the attacker's: bodies with a faction (an override, or the `.cnpc` default faction) are converted from the faction. The neutral faction converts to 0, and the magic hits no bodies.

So an allied monster (`player` faction, hostile to enemy) has only the PR bit in `mg_hit`; its rays hit enemies, not the player. Rays of vanilla enemies only have the PR bit and normally cannot hit non-player bodies; when bodies of this kind hostile to the enemy side are present (allied monsters, monsters of a hostile faction), the loader temporarily adds the EN bit to them during the ray check, while targets without a faction override are checked as in vanilla (vanilla enemies still cannot hit each other), so allied monsters do get hit by enemy attacks.

## Allied monsters

```csharp
using CradleLoader.AI;
using UnityEngine;

// Spawn a slime at (x=10, y=20) on the current map, faction player, with a behavior that follows the player and attacks enemies
AIActor? slime = AIAPI.Allies.Spawn("SLIME_0", new Vector2(10f, 20f), "mymod.ally_slime");
```

- **Load resources first**: vanilla only prepares textures and sounds for the enemies on a map when entering it; enemies spawned after the map opens must wait for their resources to load.
  Call `AIAPI.Allies.Prepare("SLIME_0")` first and `Spawn` once it returns `true` (for example, call it every frame, or right when entering the map).
  `Spawn` returns null and reports "still loading" while resources are still loading; when a PXL fails to load (or cannot be found), it returns null and reports "failed to load". Neither case leaves a half-built object behind. `Prepare` only returns a bool and does not tell the reasons apart.
  Resources may be cleared after a map change; call `Prepare` again.
- `enemyId` is a vanilla `ENEMYID` name (such as `SLIME_0`). If undefined, returns null and logs an error.
- `faction` defaults to `Factions.Player`; when `map` is omitted it is the current map, and it can only be the map that is currently writable.
- The appearance sequence matches the sudden appearance of vanilla `SummonerPlayer` (`NDAT.createByKey` → `assignMover` → `setTo` → `quitSummonAndAppear`),
  but without going through a summoner: there is no summoner count, it does not count toward clearing a battle room, and no summoner callback is called on kill.
- Kill rewards: when an allied monster kills an enemy, vanilla gives experience to the attacker through its `initPublishKill`, so the experience goes to the monster itself and the player gains none.
- On death vanilla drops items and mana as usual (`killEnemyManaSplash`).
- The tint applied by default is described below. If `behaviorId` cannot be attached, the enemy is destroyed and null is returned.
- Replacement rules (`AIAPI.Replace.Enemy`) are applied already at `assignMover`, before attaching. If the enemy happens to match a rule,
  an allied monster spawned without `behaviorId` runs the rule's behavior.

### What drives it

- **Without `behaviorId` (recommended)**: driven by the vanilla AI. Its search is replaced with "find hostile targets"; when it sees an enemy it walks over and attacks with vanilla moves, with sleep/wake and perception distance like a vanilla enemy.
- **With `behaviorId`**: the behavior tree takes over completely, the vanilla AI stops, and the tree does all movement and attacking. The tree must find targets itself: `NativeFindTarget` uses the enemy's vanilla search, and what it finds is already a hostile target;
  `AttackTarget` only hits hostile targets. The built-in `cl.helper_combat` first checks for a target, finds one with `NativeFindTarget` if there is none, then approaches and attacks.

Conversely, vanilla enemies (without a faction override) also go after allied monsters hostile to them: vanilla's default search only looks at the player, and CradleLoader adds bodies with faction overrides to the candidates when any are present,
with the same perception rules as for the player; whoever is closer and clearly visible is attacked first.

## Recoloring

Vanilla enemies have a flickering aura around them, red by default. Allied monsters get a blue aura when spawned (`AIAPI.Allies.DefaultAura`), the most visible way to tell friend from foe;
a multiplicative tint on the body (`SetTint`) barely shows on red enemies.

```csharp
AIAPI.Allies.SetAura(enemy, new Color(0.25f, 0.6f, 1f));  // make the aura blue
AIAPI.Allies.SetAura(enemy, null);                         // restore the vanilla red aura
AIAPI.Allies.DefaultAura = new Color(0.3f, 1f, 0.5f);      // default aura color applied by Spawn
```

```csharp
AIAPI.Allies.SetTint(enemy, new Color(1f, 0.5f, 0.5f));   // multiplied onto the vanilla vertex colors
AIAPI.Allies.SetTint(enemy, Color.white);                 // clear
AIAPI.Allies.DefaultTint = new Color(0.6f, 0.85f, 1f, 1f); // default color applied by Spawn; initially light blue
```

- Every time a vanilla enemy rebuilds its mesh, the tint is multiplied in after `EnemyMeshDrawer.BasicColorInit` (vertex colors of the body layer), and the normal layer is handled the same way after `EnemyAnimatorPxl.clearBaseMd`.
- Effect colors such as hit flash and freeze (`CMul`, `CAdd`) are still layered on top.
- Unlike the elemental variants of `EnemyAttr` (which change `base_color` etc.), the tint and those do not affect each other.
- Only body layers drawn by `EnemyAnimatorBase` and its subclasses are recolored; parts drawn by other `EnemyMeshDrawer` subclasses (such as eyes, outlines, an attached neck) are not.
- `Factions.Set` does not change the tint; `Allies.Spawn` applies `DefaultTint` when spawning.

## Debugging

The AI debug page shows `Faction` for the selected body; the page header lists the registered factions and non-default relations.
