# Custom map elements

Mods can define their own map elements: markers on a map whose key starts with a prefix registered by a mod are run by the mod's class when the map is entered. An element's appearance uses a `.pxl` animation (`PxlsCharacterHandle`); it can have inspection, enter/exit and per-frame logic, and its runtime state is kept in story flags.

## Defining an element

Inherit `MapElement` and mark it with `[CLMapElement]`. The class needs a `public` parameterless constructor.

```csharp
using CradleLoader.Map.Elements;
using CradleLoader.Res;
using CradleLoader.Res.Pxls;

[CLResourceFolder("pics")]
internal static class ElementPics
{
    [CLResource("lever")]
    public static PxlsCharacterHandle Lever;
}

[CLMapElement("Lever", DisplayName = "Lever", Category = "Mechanisms")]
public sealed class Lever : MapElement
{
    private bool on;

    protected override void OnEnter()
    {
        on = GetStoryFlag("on") != 0;
        SetAppearance(ElementPics.Lever, on ? "on" : "off", loop: false);
    }

    protected override bool Checkable => true;

    protected override void OnCheck()
    {
        on = !on;
        SetStoryFlag("on", on ? 1 : 0);
        PlayPose(on ? "on" : "off", loop: false);
    }
}
```

Markers on a map with keys such as `Lever` or `Lever_east` are built as this element. `Leverage` does not match (the prefix must be followed by `_` or the end).

## Prefixes

- Only letters, digits and underscores, not starting with `Exit`.
- Cannot conflict with vanilla prefixes (such as `Breakable`, `Treasure`, `Decline`, `Focus`, `start`, `Ev_`). The check is conservative: identical, one being the other plus `_` as a prefix, or, for prefixes such as `SmnC_` and `FishPond` that vanilla matches as plain string prefixes, any string-prefix containment in either direction is a conflict.
- Prefixes of two mods cannot cover each other (`Foo` and `Foo_Bar` cannot both be registered).
- A prefix applies to all maps, including vanilla maps: ordinary markers on vanilla maps that happen to start with this prefix are built as this element too. Including the mod name in the prefix (e.g. `MyModLever`) avoids collisions.
- A class that does not qualify is logged as an error and skipped; the log entry has the class name and mod name.

## Lifecycle

| Callback | When |
|---|---|
| Parameters filled in | Before entering the map. Same-named keys in the marker description are converted by type and written to `[CLElementParam]` properties |
| `OnEnter` | Entering the map. Afterwards the inspection event is built and per-frame updates start |
| `OnUpdate(ts)` | Every frame while the map is active. `ts` has the same unit as `Map2d.TS`; 1 is one frame of 1/60 second |
| `OnPlayerEnter` / `OnPlayerExit` | The player's collision box starts / stops intersecting the element's rectangle. If already inside the rectangle when entering the map, `OnPlayerEnter` fires on the next frame |
| `OnCheck` | The player presses the inspect key on the element. Runs inside a vanilla event |
| `OnActivate` / `OnDeactivate` | A script or puzzle calls the marker's `activate()` / `deactivate()` |
| `OnLeave` | Leaving the map. `OnPlayerExit` is not called when leaving the map |

`CheckDescription` is read only after `OnEnter`, so the hint text can be decided in `OnEnter`. `CheckDescription` is resolved like vanilla `check_desc_name`: a TX key first, and the raw text if not found.

An exception thrown by one callback is only logged; it affects neither other elements nor other callbacks of the same element.

## Parameters

```csharp
[CLMapElement("Platform")]
public sealed class Platform : MapElement
{
    [CLElementParam("speed")]
    public float Speed { get; set; } = 1f;

    [CLElementParam("dir")]
    public int Dir { get; set; }
}
```

Write `speed 2.5 dir 1` in the marker description. Supports `string`, `int`, `float`, `bool` (`1`/`0`/`true`/`false`) and enums. When conversion fails, a warning is logged and the property keeps its original value. For a repeated key, the first value is used.

## Appearance

- `SetAppearance(handle, pose, loop)`: shows a pose animation. If the resource is not ready, it is shown once ready.
- `PlayPose(pose, loop)`: switches to another pose in the same resource.
- `IsPoseFinished`: a non-looping pose has finished playing.
- `ClearAppearance()`: stops showing.
- `AppearanceOffset` (pixels), `Flip` (horizontal mirror).

Frame durations come from each frame's duration in the `.pxl` (in units of 1/60 second), and playback follows the same rules as vanilla `BasicAnimator`: looping poses wrap around from frame `loop_to`. The appearance takes the first non-empty sequence in the pose (usually the left-facing one), and facing is mirrored with `Flip`.

## Story flags

`GetStoryFlag(name)` / `SetStoryFlag(name, value)` read and write story flags (vanilla SF, the same table as `CLAPI.Game.Progress.GetStoryFlag`), with values 0..255; `SetStoryFlag` throws `ArgumentOutOfRangeException` for values out of range and writes nothing. Keys get a prefix automatically:

```
CLE_<Prefix>_<mapKey>_<markerKey>_<name>
```

For example, `Lever` on `Lever_east` of `forest_a` writing `SetStoryFlag("on", 1)` gets the save key `CLE_Lever_forest_a_Lever_east_on`. An element's state should be written to story flags; the object itself is not saved. Restore it from story flags when entering the map (as in `OnEnter` above).

## Inspection event

When `Checkable` is `true`, the element builds an inspection event after the map is entered, covering the marker's rectangle. When the player presses the inspect key within it, `OnCheck` is called. The event is removed when leaving the map.

## Running vanilla scripts

`Run(script)` runs a script inside a vanilla event, one command per line. The script is inserted at the front of the event queue as a new event: it runs as soon as the running event (such as the inspection event) ends, ahead of other queued events.

```csharp
protected override void OnCheck()
{
    Run("CHANGE_EVENT CL_LEVER_DONE");
}
```

## Performance

- `OnUpdate` is called every frame; do only the necessary computation.
- Appearance frames are advanced by the framework; there is no need to advance animations in `OnUpdate`.
