# Custom particle effects (.ceffect)

A `.ceffect` is a text file whose body is the game's vanilla particle script (the `.particle` syntax), with section headers marking each particle and timeline. A mod's `.ceffect` is embedded in its dll, registered into the vanilla particle loader when the game starts, and played by key afterwards.

In CradleToolkit: Add → New Item → CradleLoader → Particle Effect (.ceffect). The top of the editor lists the sections in the file (Effects in this file), and the bottom shows the source and the problem list. Saving generates `X.ceffect.g.cs`; see below.

## File format

A section header takes a line of its own; there are three kinds:

| Section header | Kind | How it is played |
| --- | --- | --- |
| `/* ___ KEY ___ */` | Particle, a single particle | `SpawnParticle` |
| `/* ___ SETTER.KEY ___ */` | Timeline, a SETTER timeline | `PlayTimeline` |
| `/* ___ AGD.KEY ___ */` | AttackGhost, attack afterimage (AGD) | Can only be queried with `ContainsAttackGhost` |

Rules:

- KEY contains only letters, digits and underscores.
- KEYs of the same kind of section cannot repeat across all `.ceffect` files. Particles, timelines and afterimages are checked for duplicates separately.
- Lines after a section header and before the next one are the body, passed to the vanilla loader as is. For the body syntax see vanilla `.particle` scripts; CradleLoader only reads section headers and `@` lines.
- `@name` on a line of its own, where name is the file name (without extension) of another `.ceffect`. It looks for the file in the same mod first, then for a file with the same name in other mods (if several, the one whose assembly name sorts first); when found, its content is merged in front; `@` lines that cannot be resolved are passed to vanilla as is. Circular references are an error.
- File names (without `.ceffect`) can only use letters, digits and underscores, and cannot repeat within a mod; different mods can have files with the same name without affecting each other. The last segment of the embedded resource name is the file name, so the file name of `MyMod.Sparks.ceffect` is `Sparks`. Sharing a name with a vanilla particle file (e.g. `magic`) does not affect vanilla: mod files are all merged into the loader's own runtime file and never replace vanilla files.
- Section keys are global (the game finds particles and timelines by key), so they should carry a mod prefix; when creating a `.ceffect` in VS, the keys in the template get the mod Id prefix automatically.
- A faulty file only skips itself, logging one error, while the rest register as usual: duplicate names within the same mod (the first in order stays), section keys colliding with another file, and section headers too malformed to parse.
- At most 2097152 characters per file, and at most 16777216 characters across all files.

The smallest example (the template content, file name `Sparks.ceffect`):

```
/* ___ Sparks_spark ___ */
count 12
maxt 36
type CIRCLE
zm 12 24
slen 0 48
alp 255 0

/* ___ SETTER.Sparks_preview ___ */
Sparks_spark
```

`Sparks_spark` is a single particle whose body is vanilla particle parameters. `SETTER.Sparks_preview` is a timeline whose body is a vanilla SETTER script, here directly referencing the particle in the same file.

## Generated keys

Saving generates `X.ceffect.g.cs` (`X` is the file name), an `internal static class X` matching the sections in the file:

| Generated member | Type | Matching section |
| --- | --- | --- |
| `X.Particles.<KEY>` | `ParticleKey` | `/* ___ KEY ___ */` |
| `X.Timelines.<KEY>` | `TimelineKey` | `/* ___ SETTER.KEY ___ */` (without `SETTER.`) |
| `X.AttackGhosts.<KEY>` | `AttackGhostKey` | `/* ___ AGD.KEY ___ */` (without `AGD.`) |

The generated class is only visible within its own assembly, and its namespace follows the project's default namespace.

## Registration

- **Automatic**: when the game starts, embedded resources in each mod assembly whose name ends with `.ceffect` are registered. CradleToolkit sets `.ceffect` files in the project to EmbeddedResource.
- **Manual**: `ParticlesAPI.Effects.Files.RegisterEmbedded(Assembly owner, string resourceName, string virtualName = null)`, which can specify the file name. Call it in the mod's Awake; calling it after registration has been sealed throws `InvalidOperationException`.
- `ParticlesAPI.Effects.Files.Registered` lists the registered files (`EffectFileRecord`, with `Owner`, `ResourceName`, `VirtualName`); `IsSealed` tells whether registration has been sealed.

## Playing

`CradleLoader.Particles.ParticlesAPI.Effects` is the entry point:

| Member | Purpose |
| --- | --- |
| `ContainsParticle(key)`, `ContainsTimeline(key)`, `ContainsAttackGhost(key)` | Whether the key is registered. The argument can be a generated `ParticleKey` etc., or a string |
| `SpawnParticle(key, request)`, `TrySpawnParticle(key, request, out runtime, out failure)` | Spawns a single particle. `Spawn` throws `InvalidOperationException` on failure; `Try` returns `false`, with the reason in `EffectPlayFailure` |
| `PlayTimeline(key, request)`, `TryPlayTimeline(key, request, out runtime, out failure)` | Plays a SETTER timeline; failures are handled as above |
| `BeginScope()` | Opens an `EffectScope`; `Dispose()` stops every instance it played |

Values of `EffectPlayFailure`: `MapNotLoaded` (no map, or the target layer is not ready yet), `KeyNotFound`, `EffectContainerFull` (the effect container is full), `TargetUnavailable` (the followed target is unavailable right now).

Coordinates are all map coordinates (tiles).

`ParticleSpawnRequest` (created with `ParticleSpawnRequest.At(x, y, z = 0)`):

| Member | Purpose |
| --- | --- |
| `WithLife(frames)` | Lifetime in frames, at least 1 (otherwise throws `ArgumentOutOfRangeException`). Only takes effect when the template declares `time maxt` (vanilla rep_time); without this call, it plays with the template's `maxt` |
| `WithDelay(frames)` | Starts after a delay of `frames` frames; cannot be negative. Shares the start offset with `WithStartAge`; the later call overrides the earlier |
| `WithStartAge(frames)` | Starts as if `frames` frames have already passed; cannot be negative. Shares the start offset with `WithDelay`; the later call overrides the earlier |
| `OnLayer(layer)` | The layer it is on |

`EffectPlayRequest` (created with `EffectPlayRequest.At(x, y)` or `Following(...)`):

| Member | Purpose |
| --- | --- |
| `At(x, y)` | Fixed map coordinates |
| `Following(target, onTargetLost = StopTimeline)` | Follows an `IMapDrawTarget`, such as `MagicObject` or `MagicEntity`. When the target is gone, `onTargetLost` decides what happens |
| `Follow(owner, point)` | Follows a vanilla character or monster (`IEfPInteractale`); `point` is an `EffectFollowPoint`: `Caster`, `Target`, `Hip`, `Head`, `MagicPosition` (the magic's current position; the old name `Source` is obsolete and behaves the same), `Destination`, `MagicCircle`; see the API comments for which point each value takes. Cannot be combined with `Following` |
| `OnLayer(layer)` | `EffectLayer.World` (normal layer, default) or `WorldTop` (top layer) |
| `Set(key, value)` | A variable for this playback, a number or string, referenced as `&key` in the script |

`EffectRuntime` is the playback handle: `Key`, `IsAlive`, `State` (`EffectRuntimeState`: `Playing`, `Stopped`, `Completed`), `Stop(mode)` and `Dispose()`. The `mode` of `Stop` is an `EffectStopMode`:

- `TimelineOnly`: only stops the timeline itself; particles it spawned keep playing to the end.
- `IncludeSpawnedEffects` (default): spawned particles stop too.

`EffectTargetLostBehavior` is what happens after the followed target is gone:

- `StopTimeline` (default): stops the timeline; particles already spawned play to the end.
- `Freeze`: the timeline keeps running according to its script, and particles stay at the last followed position.
- `StopAll`: particles are cleared immediately too.

```csharp
using CradleLoader.Particles;
using CradleLoader.Particles.Effects;

if (!ParticlesAPI.Effects.TrySpawnParticle(Sparks.Particles.Sparks_spark,
        ParticleSpawnRequest.At(x, y).WithLife(20), out EffectRuntime spark, out EffectPlayFailure failure))
{
    // failure tells why nothing was spawned
}
```

In magic, `context.Magic.PlayEffect(key, position)` plays a particle or timeline once; to pass variables or follow a target, use `PlayEffect(key, request)`; the vanilla grenade explosion has a ready-made `context.Magic.PlayBombExplosion(position, radius)`. See [Custom magic](../Magic/README.md).

A timeline that follows a magic object and is stopped together at the end:

```csharp
using (EffectScope scope = ParticlesAPI.Effects.BeginScope())
{
    scope.PlayTimeline(Sparks.Timelines.Sparks_preview,
        EffectPlayRequest.Following(missile, EffectTargetLostBehavior.StopTimeline).Set("power", 2));

    await context.DelayFramesAsync(60, cancellationToken);
}   // leaving using: stops every instance in the scope
```

## Debugging

Open the mod console in game (see [Mod console](../DevConsole/README.md)); the debug window opens with it; switch to the **Particles** page. This page lists the `.ceffect` files registered by loaded mods; after changing a file, rebuild the mod and restart the game to see it.

- The top shows how many files are registered. When there are none, it suggests adding some to a mod; when registration has errors, it points to the BepInEx log.
- **Files**: files are listed on the left, each with its number of sections and the assembly it comes from.
- **Preview**: **Definitions** at the top lists the sections of the selected file (kind, name, line number); click one to select it; below, it plays in an isolated offscreen view without touching the map. `X`, `Y`, `Z` are the play position, `Life(fr)` is the frame count (at least 1), and `Zoom` adjusts the view scale. Buttons are **Play / restart** and **Stop**; with **Loop** on, it replays 0.6 seconds after each run finishes.
- **Source**: shows the source of the selected file.
