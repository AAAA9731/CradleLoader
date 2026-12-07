# Custom magic (Magic)

Mods can add new magic: with a name, icon, MP cost and chant time, running a piece of C# code when cast. Write a `.cmagic` definition file in CradleToolkit, and registration code is generated on save; the casting logic goes in `X.cmagic.cs` next to it. At startup CradleLoader scans mod assemblies for definitions and puts them into the vanilla magic table.

## Three files

A magic consists of three files. The file name (without extension) is the generated class name, so it must be a valid C# identifier and not a keyword.

| File | Written by | Content |
| --- | --- | --- |
| `X.cmagic` | Editor | Static parameters (XML): Id, name, description, icon, base values, custom properties |
| `X.cmagic.cs` | Author | `RunAsync`, the code run when casting; the other half of class `X` |
| `X.cmagic.g.cs` | Generator | Generated when the `.cmagic` is saved: registration entry, `Id` constant, static members for base values and custom properties. Do not edit; the next save overwrites it |

`X.cmagic.cs` is only created when missing; an existing file is never overwritten as a whole.

## Definition file

In CradleToolkit: Add → New Item → CradleLoader → Magic (.cmagic). A new item comes with two files, `X.cmagic` and `X.cmagic.cs`, and the Id is generated as "project name.file name" (lowercase). Double-click the `.cmagic` to open the form editor.

Attributes of the root element:

| Attribute | Meaning |
| --- | --- |
| `Version` | Format version, currently `1` |
| `Id` | String Id, at least two segments joined with `.`, each a valid C# identifier, e.g. `mymod.fireball`. Saves store the number assigned by CradleLoader, not this string. Do not change it after release |
| `Name` | Name in the magic menu. Plain text, or `&&key` (a string from `.clang`, following the game language). When blank, the Id is shown |
| `Description` | Description under the name in the menu, written like `Name` |
| `Icon` | Id of a Res image, e.g. `Icons.Fireball`, i.e. `ClassName.FieldName` generated from `.cres` (same as in the CUI Image dropdown). When empty, the icon of vanilla Energy Ball is used |

Attributes of `<Base>` are vanilla magic values. The editor groups them into Casting, Mana and Combat:

| Attribute | Name in editor | Meaning in game |
| --- | --- | --- |
| `MpCost` | MP cost | MP spent on casting, ≥ 0 |
| `CastTime` | Chant time (frames) | Chant frames, rounded. 60 frames is about 1 second |
| `PrepareTime` | Wind-up (frames) | Frames from starting the cast until the chant bar starts filling, default 14 |
| `MpCrystalizeRatio` | Mana dropped | Fraction (0–1) of spent MP scattered as mana while enemies are watching the player. Outside battle all of it scatters; in puzzle rooms none does |
| `NeutralCrystalizeRatio` | Recollectable share | Fraction (0–1) of scattered mana the player can also absorb back; the rest only enemies can absorb |
| `ManaDrainLock` | Absorb lock (frames) | Frames after casting during which the player cannot absorb mana, default 5. At most 60 when no enemy is watching the player |
| `ProjectilePower` | Projectile power | Strength when projectiles collide: the larger breaks the smaller; equal ones both break. Default 100 |
| `ShotgunRatio` | Shotgun ratio | When the Shotgun skill fires this magic early, the damage is this multiple of its base damage. Default 1.5 |
| `SuperArmorTiredTime` | Super armor stagger (frames) | Frames an enemy in super armor is staggered when hit, at least the enemy's own value, halved for large enemies. Shotgun uses it too. Default 0 |

`MpCost`, `CastTime`, `MpCrystalizeRatio` and `NeutralCrystalizeRatio` are 0 when not written. A negative value or a ratio outside 0–1 is logged as an error at startup and the magic is skipped.

Each row in `<Properties>` generates a read-only `public static` property, read by name directly in code:

| Attribute | Meaning |
| --- | --- |
| `Name` | A C# identifier, not a keyword, unique within the magic, and not the same as a generated member (`Id`, `MpCost`, etc.) |
| `Type` | `Int`, `Float`, `Bool` or `String`, generating `int`, `float`, `bool`, `string` |
| `Value` | Matching `Type`: an integer, a number (e.g. `2.5`), `true` or `false`, or any text |

## Editor

The top of the definition editor previews the magic (icon, name, description), with fields grouped below: Basics (Id, Name, Description, Icon), Casting, Mana, Combat, Custom properties, Code. Custom properties is a table where rows can be added, removed and moved up and down; duplicate names or values not matching their type are reported under the table.

**Go to RunAsync** in the Code group fills in missing code: creates `X.cmagic.cs` if there is none, adds an empty `RunAsync` if there is none (leaving an existing method of the same name alone), then jumps to it. If the file name cannot be a C# class name, it first prompts for a rename.

## RunAsync

Each magic's `X.cmagic.cs` has this one method, with a fixed signature:

```csharp
private Task RunAsync(MagicRuntimeContext context, CancellationToken cancellationToken)
```

- Called once per actual cast. Each cast has its own code-behind instance, so instance fields do not affect each other between concurrent casts.
- The magic runs as long as the Task is alive. When the Task completes, is canceled or throws, the magic ends immediately; the `MagicObject`s created by this cast and the attached images and animations are released with it.
- When the vanilla magic entity is killed, or its container is destroyed (e.g. on a map change), `cancellationToken` is canceled: the pending `await` throws a cancellation exception, and `finally` runs as usual.
- Exceptions thrown by the Task go to the error log and can be seen with the console's `errors` command.
- The time unit is frames. `context.Clock.DeltaFrames` is the frame delta of this Tick, 1 at normal speed; it gets smaller under time stop or slow motion, and waits get longer accordingly.
- Continuations after `await` run on the game's main thread.
- Magic that needs to keep running loops on `await context.NextTickAsync(cancellationToken)`; the magic ends as soon as the Task ends.

## Runtime API

The following types are all in `CradleLoader.Magic.Runtime`. Coordinates are all map coordinates (tiles), not pixels.

### MagicRuntimeContext

| Member | Purpose |
| --- | --- |
| `Definition` | The `MagicDefinition` of this cast, with Id, name and base values |
| `InstanceId` | Sequence number of this cast within the process, for matching up logs |
| `Clock` | `MagicClock`: `DeltaFrames` (frame delta of this Tick), `ElapsedFrames` (accumulated frames), `Ticks` (number of advances) |
| `Self` | `MagicEntity`, the magic entity created by the cast |
| `Caster` | The caster (`m2d.M2Attackable`); `null` once it has left |
| `Player` | The current player (`nel.PR`); `null` when not present |
| `Map` | The current map (`m2d.Map2d`); `null` when there is no map |
| `World` | `MagicWorldServices` |
| `Magic` | `MagicApi`, for creating objects and playing particles |
| `NextTickAsync(ct)` | Waits until the next Tick |
| `DelayFramesAsync(frames, ct)` | Waits a number of frames, in the same unit as `DeltaFrames`; a non-positive frame count is the same as `NextTickAsync` |
| `WaitUntilAsync(predicate, ct)` | Waits until the predicate is true. The predicate is evaluated once per Tick on the main thread; do not do heavy work in it |

### MagicEntity

| Member | Purpose |
| --- | --- |
| `Position` | Map coordinates |
| `Velocity` | Displacement per frame (tiles/frame). `Integrate(clock)` advances one step by it, i.e. `Position += Velocity * DeltaFrames` |
| `IsAlive` | Whether the vanilla entity is still the one of this cast. Once false, `Position` and `Velocity` read the last known values, and writes only update these values without writing back to the vanilla entity |
| `IsFacingRight` | Cast direction |
| `AimPosition` | The aim point vanilla computed for this cast |
| `Explode(at, radius, hpDamage, mpDamage = 0)` | Does an explosion check at `at` with radius `radius` (tiles), hitting only the side hostile to the caster (cast by the player hits enemies, cast by enemies hits the player side, cast by the neutral faction hits nobody), at most once per target; returns `true` if anything was hit |
| `PlaySound(cue)` | Plays a vanilla sound effect at the entity's position |

### MagicWorldServices

| Member | Purpose |
| --- | --- |
| `FrameCount` | Vanilla's global frame count |
| `IsNight`, `DangerLevel` | Whether it is currently night; the current danger level |
| `NextFloat()`, `NextFloat(min, max)`, `NextInt(minInclusive, maxExclusive)` | Random numbers. Each cast has its own random source and does not affect vanilla randomness |
| `IsInCamera(center, width, height, marginPixels = 0)` | Whether the `width` × `height` (tiles) rectangle centered on `center` is within the camera, with `marginPixels` the number of pixels to expand outward; used for "end when it flies off screen". `false` when there is no map |
| `Enemies` | Living enemies on the current map; each access returns a new list |
| `FindNearestEnemy(from, maxDistance)` | The living enemy nearest to `from`, no farther than `maxDistance`; `null` if there is none |

### MagicApi

| Member | Purpose |
| --- | --- |
| `CreateObject()` | Creates a `MagicObject` owned by this cast. Calling it after the magic ends throws `InvalidOperationException` |
| `PlayEffect(key, position)` | Plays a particle or timeline once at map coordinates. `key` can be a vanilla particle name or timeline name, or a key registered in a `.ceffect`; see [Custom particle effects](../Particles/README.md). Timelines also receive the two variables `tx` and `ty`, whose values are `position`. Returns `false` when the key does not exist or there is no map; only particles can return `false` because the effect container is full; timelines have no such limit |
| `PlayEffect(key, request)` | Same as above, with the position given by an `EffectPlayRequest`: timelines play with the request's position or follow target, layer and variables; single particles have no variables and do not follow, using only the request's coordinates and layer. Returns `false` when `request` is `null`. For writing a request see [Custom particle effects](../Particles/README.md) |
| `PlayBombExplosion(position, radius)` | Plays the vanilla grenade explosion effect (timeline `itembomb_explode`); `radius` (tiles, same as `Self.Explode`) sets the explosion size. Only plays the effect without dealing damage; use `Self.Explode` for damage. Returns `false` when `radius` is not greater than 0 or there is no map |

### MagicObject

An object at map coordinates, carrying images and sprite sheet animations.

| Member | Purpose |
| --- | --- |
| `Position` | Map coordinates |
| `Velocity` | Displacement per frame. The object does not move by itself; call `Advance(clock)` to advance one step |
| `Rotation` | Rotation, in radians |
| `Scale` | Uniform scale |
| `Active` | When off, it is not drawn; attachments are kept |
| `IsDisposed` | Whether it has been released |
| `Advance(clock)` | Advances by one Tick's displacement according to `Velocity` |
| `AttachImage(...)` | Attaches a static image, returns a `MagicImageHandle` |
| `AttachAnimation(animationId)` | Attaches a registered sprite sheet animation, returns a `MagicAnimationHandle` |
| `Dispose()` | Releases early. It is released automatically when the magic ends, so calling it by hand is not required |

Common properties of attachments are on `MagicVisualHandle`: `Offset` (pixels, relative to the object origin, Y up), `Opacity`, `Visible`, `Order`, and they can be `Dispose()`d. `MagicImageHandle` also has `TintArgb`, `PixelScale`, `FlipX`; `MagicAnimationHandle` also has `Playing`, `Loop`, `IsFinished`, `TintArgb` and `Restart()`.

### Images and animations

`AttachImage` can be written in two ways:

```csharp
missile.AttachImage("effects/fireball.png");       // relative path under the mod's Res folder, with extension
missile.AttachImage("othermod:shared/spark.png");  // borrow a Res image from another mod
missile.AttachImage(MagicImages.Missile);          // an XX.MImage field marked [CLResource]
```

A relative path without a prefix maps automatically to the Res folder of the mod that declares this magic, with no mounting needed. A prefixed path is resolved through `CLAPI.Res.For("othermod")`, and that mod must have mounted it itself (e.g. `CLAPI.Res.For("othermod").MountDefault()` in its Awake). Image paths in animation specs follow the same rules.

Sprite sheet animations (Animation) must be registered first and then attached by id. Animation frames advance with this cast's `Clock` and stop together under time stop. Particle effects (`MagicApi.PlayEffect`, playing `.ceffect` or vanilla particles and timelines) are a different system: they are not attached to objects and have no sprite sheets or frames; do not mix the two.

```csharp
MagicAPI.RegisterAnimation("mymod.spark", new MagicAnimationSpec("effects/spark.png")
{
    Columns = 4,
    Rows = 2,
    FramesPerStep = 2f,
});

MagicAnimationHandle spark = missile.AttachAnimation("mymod.spark");
```

Properties of `MagicAnimationSpec`:

| Property | Meaning |
| --- | --- |
| `TextureResourceId` | Constructor argument, the image id of the sprite sheet, written like `AttachImage` |
| `Columns`, `Rows` | Columns and rows of the sprite sheet, default 1 |
| `FrameCount` | Actual number of frames; 0 means `Columns` × `Rows` |
| `FramesPerStep` | Game frames each animation frame lasts, default 2 |
| `Loop` | Whether it loops, default `true` |
| `TintArgb` | ARGB tint, default `0xFFFFFFFF` (no tint) |
| `PixelScale` | How many pixels one texture pixel is drawn as, default 1 |
| `OffsetX`, `OffsetY` | Offset relative to the object origin (pixels, Y up) |

`AttachAnimation` throws `MagicResourceException` when the id is not found, and the cast ends with it. Registration must be done before casting, usually at mod startup. Registering the same id again overrides the previous one and logs a warning.

## Granting to the player

After a custom magic is registered, the player does not learn it automatically; grant it in code. `CradleLoader.Magic.MagicAPI`:

| Member | Purpose |
| --- | --- |
| `IsRegistered(magicId)` | Whether registration succeeded. Returns `false` for magic that failed to register |
| `GetDefinition(magicId)` | The static definition; `null` when not registered |
| `GetNumericId(magicId)` | The number assigned by CradleLoader (`MGKIND`); 0 when not registered. This is what saves store |
| `IsGranted(magicId)` | Whether the player has learned it |
| `Grant(magicId, maxGrade = 0)` | Makes the player learn it. Returns `false` when the player is not present or the magic is not registered. When first learned, the grade is `maxGrade`; calling again once learned raises the grade by 1, but not below `maxGrade` |
| `Revoke(magicId)` | Takes it back |
| `RegisterAnimation(animationId, spec)` | Registers a sprite sheet animation, see above |

```csharp
using CradleLoader.Magic;

MagicAPI.Grant(HomingMissile.Id);
```

## Example: homing missile

`HomingMissile.cmagic`:

```xml
<?xml version="1.0" encoding="utf-8"?>
<Magic Version="1" Id="cltest.homing_missile" Name="Test Homing Missile" Description="A small missile that flies to the nearest enemy and explodes." Icon="">
  <Base MpCost="20" CastTime="25" MpCrystalizeRatio="0.45" NeutralCrystalizeRatio="0.25" PrepareTime="7" ManaDrainLock="45" ProjectilePower="100" ShotgunRatio="2" SuperArmorTiredTime="10" />
  <Properties>
    <Property Name="Damage" Type="Int" Value="60" />
    <Property Name="Radius" Type="Float" Value="2.5" />
    <Property Name="Speed" Type="Float" Value="0.25" />
    <Property Name="Range" Type="Float" Value="20" />
    <Property Name="Life" Type="Int" Value="240" />
  </Properties>
</Magic>
```

`RunAsync` in `HomingMissile.cmagic.cs` (with the test counters removed):

```csharp
using System.Threading;
using System.Threading.Tasks;
using CradleLoader.Magic.Runtime;
using UnityEngine;

namespace CLTest.Magic
{
    public sealed partial class HomingMissile
    {
        private async Task RunAsync(
            MagicRuntimeContext context,
            CancellationToken cancellationToken)
        {
            MagicObject missile = context.Magic.CreateObject();
            missile.AttachImage(MagicImages.Missile);
            Vector2 position = context.Self.Position;
            missile.Position = position;

            // Fly in the cast direction first, turning a little toward the nearest enemy each frame; explode on contact or after Life frames.
            Vector2 velocity = new Vector2(context.Self.IsFacingRight ? Speed : -Speed, 0f);
            nel.NelEnemy target = null;
            for (int frame = 0; frame < Life; frame++)
            {
                if (target == null || !target.is_alive)
                {
                    target = context.World.FindNearestEnemy(position, Range);
                }

                if (target != null)
                {
                    Vector2 toTarget = new Vector2(target.x, target.y) - position;
                    if (toTarget.magnitude < 0.6f)
                    {
                        break;
                    }

                    velocity = Vector2.Lerp(velocity, toTarget.normalized * Speed, 0.12f);
                }

                position += velocity * context.Clock.DeltaFrames;
                context.Self.Position = position;
                missile.Position = position;
                await context.NextTickAsync(cancellationToken);
            }

            missile.Dispose();
            context.Self.Explode(position, Radius, Damage);
            context.Magic.PlayBombExplosion(position, Radius);
        }
    }
}
```

`Damage`, `Radius`, `Speed`, `Range` and `Life` are generated static properties. The image `missile.png` goes under the mod's `Res/magic/` and is obtained through the `MagicImages.Missile` field (marked `[CLResource("missile.png")]` in a class with `[CLResourceFolder("magic")]`).
