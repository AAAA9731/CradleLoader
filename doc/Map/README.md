# Custom maps (Map)

Mods can make their own maps: draw a `.cmap` with the game's vanilla chips in CradleToolkit's CMap Editor, link maps together with `.cmapc`, and attach C# events, custom map elements, or replace vanilla maps. At runtime CradleLoader compiles `.cmap` into the game's TMAP files and hands them to the game to load.

## .cmap files

A `.cmap` is XML with root element `<cmap>`. It contains the map key, size, background color, a number of layers, and an optional `<script>` (map script, see [Scripts.md](Scripts.md)).

| Attribute | Meaning |
| --- | --- |
| `version` | Must be `1` |
| `key` | Map key, required; see the "Map keys" section |
| `width`, `height` | Width and height in tiles (1 tile = 28 pixels), default 32 and 18, range 1 to 2340 |
| `background` | Background color, `#RRGGBB` or `#RRGGBBAA`, default `#F5FFEE` |
| `comment` | Map comment. The game uses it as this map's Meta |

Layers are `<layer>` with a required `name`. The layer with `key="true"` is the key layer; every map must have exactly one. Elements are written inside layers:

| Element | Required attributes | Description |
| --- | --- | --- |
| `chip` | `image`, `x`, `y` | A chip. `image` is `folder/file.png#chipNumber`, e.g. `forest_p/block_b_0.png#471`; after `#` is the chip number in the game. `x`, `y` are tile coordinates |
| `picture` | `image`, `x`, `y` | A decoration image. `x`, `y` are the tile coordinates of the image center. `image` is a vanilla image, or `res:path` for the mod's own image (see the "Mod images" section) |
| `labelPoint` | `key`, `x`, `y`, `width`, `height` | A marker, which is a rectangle (in tiles). `key` decides what it is for; see the topic pages |
| `gradation`, `subMap`, `joint` | | Gradients, submaps and lines. Only drawn in the editor and not covered here; see `CmapDocument.cs` for details |

chip and picture can also have `rotation`, `flip`, `opacity` (0 to 100, default 100) and `id` (unique within the map). For chips, `rotation` is a number of 90° turns (mod 4); for pictures it is degrees.

`focusX` and `focusY` of a labelPoint are its focus, in tiles, counted from the top-left corner of the rectangle: `0` is the center of the first tile, `-1` is the center of the rectangle, and `-1` when omitted. Spawn positions and camera targeting both use the focus.

`<cmap>` also has `csp`, `meshRects` and `editorAdditional`, extra data for the TMAP header, not covered here. Value checks are done in `CmapDocument.Validate`; `CmapDocument.Parse` throws `CmapFormatException` on an invalid file.

### Minimal example

```xml
<?xml version="1.0" encoding="utf-8"?>
<cmap version="1" key="mymod_room" width="8" height="8">
  <layers>
    <layer name="main" key="true">
      <labelPoint key="start" x="2" y="6" width="1" height="1" focusX="0" focusY="0" />
      <labelPoint key="ExitD_front" x="6" y="6" width="1" height="1" focusX="0" focusY="0" />
      <chip image="forest_p/block_b_0.png#471" x="0" y="7" />
      <chip image="forest_p/block_b_0.png#471" x="1" y="7" />
      <chip image="forest_p/block_b_0.png#471" x="2" y="7" />
      <chip image="forest_p/block_b_0.png#471" x="3" y="7" />
      <chip image="forest_p/block_b_0.png#471" x="4" y="7" />
      <chip image="forest_p/block_b_0.png#471" x="5" y="7" />
      <chip image="forest_p/block_b_0.png#471" x="6" y="7" />
      <chip image="forest_p/block_b_0.png#471" x="7" y="7" />
    </layer>
  </layers>
</cmap>
```

`start` is the spawn marker for when the player enters the map; the game uses it to position the player. `ExitD_front` is a door, and where it leads is written in the `.cmapc` (see [Connections.md](Connections.md)).

### Editing with CMap Editor

Normally you edit `.cmap` with CradleToolkit's **CMap Editor**; its window title contains `[CMap Editor]`.

- On first open, if the vanilla chips have not been extracted yet, the top shows *Original map chips are not extracted yet*; click **Extract** and `MapAssetExtractor` extracts them from the game. The extraction result is cached per game folder.
- The **Chips** page lists vanilla chips, searchable by name or path. The **Elements** page lists game map elements and the `[CLMapElement]`s compiled from this project; the latter require building the project first.
- Brush B, rectangle U, erase E, pick I, marker L, select V; R rotates, F flips.
- **File** menu: `New from vanilla map...` starts from a vanilla map, `Map script...` edits `<script>`, `Save` (Ctrl+S) saves.
- The layer panel's context menu has `Set as key layer` for setting the key layer.

After saving, `CradleCmapGenerator` packs the `.cmap` into `X.cmap.g.cs`; see the next section.

### Mod images

A picture's `image` can be `res:` plus a path to use an image from the mod package's `Res/`; the path is relative to `Res/`, separated by `/`:

```xml
<picture image="res:MapImages/sign.png" x="9" y="8" />
```

- Only usable on pictures. A chip with `res:` makes the whole file invalid (`CmapFormatException`).
- Supports png, jpg, jpeg, at most 2048 pixels per side. Paths cannot contain `..`, `:` or `#`. Images are shown at their original size, 28 pixels per tile, like vanilla images.
- Images are read when the map is installed (`[CLCmap]`, `.cmapc`, `Replace.Map`, `LoadAndEnterCmap`) and registered in the game as image folder `cl_img_<number>`. Numbers start at 65536 and are recorded by "assembly name:path" in `BepInEx\CradleLoader\map-images.txt`, reused in later sessions, so a save made on such a map still shows them when loaded directly next time. Do not edit or delete this file by hand.
- An image that is missing, unreadable or larger than 2048: that picture is skipped and one log entry is written (once per run per image); the map loads as usual.
- If an image file is changed within the same world, reload the save to see the new image: the image has already been drawn into the game's atlas.

In CMap Editor:

- The top row of the **Chips** page is **Mod images (Res folder)**, listing images under the project's `Res\` (the `.cmap` must be inside a mod project, with a `.csproj` found going up).
- **Import image...** copies the selected image into `Res\MapImages\`: identical content reuses the existing file, a same name with different content gets `_2`, `_3`. After import it becomes the current brush.
- Click with the brush to place a picture, with the image's top-left corner aligned to the clicked tile. R rotates by 90°; after placing, Rotation on the right can be set to any angle. The rectangle tool cannot use mod images.
- Thumbnails and the canvas need the extracted vanilla chips (Extract at the top).

## Using it in a mod

```csharp
using CradleLoader.Map;

// Class generated by CradleCmapGenerator from MyRoom.cmap; do not edit by hand:
[CLCmap]
internal static class MyRoom
{
    public static string Xml => ...;                             // XML of the .cmap
    public static MapTransition Enter(Type pluginType) => ...;   // compile, write and enter
}

// Enter this map:
MapTransition transition = MyRoom.Enter(typeof(ModEntry));
```

`[CLCmap]` makes the startup scan register this map. `Enter`'s `pluginType` takes any type in the mod assembly, such as the project template's entry class `ModEntry`, used to confirm ownership. Do not write `typeof(Plugin)`: when the file references the `CradleLoader` namespace, it refers to the loader's own class, and entering reports that the map belongs to someone else. With hand-written XML you can also call `MapAPI.LoadAndEnterCmap(string xml, Type ownerType, string sourceName = ".cmap")` directly, or the overload that takes a `CmapDocument`.

`MapTransition` is the handle of the map change: `Status` (`Pending`, `Completed`, `Failed`), `Error`, `IsFinished`, `TargetKey`, `FilePath`. `Finished` fires once on the main thread on success or failure.

Use `MapAPI.Current` for the current map; it returns a `LiveMap`. It is `null` on the title screen, while loading a save, or before entering the game. A `LiveMap` becomes invalid after a map change, and calling `GetElements`, `AddChip` etc. afterwards throws `InvalidLiveMapException`.

```csharp
LiveMap map = MapAPI.Current;
if (map != null) map.AddChip("main", "forest_p/block_b_0.png#471", 3, 7);
```

### What happens on enter

`LoadAndEnterCmap` does the following in order:

1. Confirms the game world has been entered (otherwise throws `InvalidOperationException`) and that the key is not registered or owned by another assembly.
2. Compiles the `.cmap` and writes the game's `StreamingAssets/m2d/<key>.tmap`; writes `<key>.cmd` when `<script>` is not empty.
3. If the key is not in the game's map list `__m2d_list.dat`, appends it, then rebuilds the game's map object for this map. From then on the new file is read.
4. Hands over to the game's asynchronous map change. During loading the screen is covered by the vanilla map change mask. After entering, the player is placed at the `start` marker, or at the center of the map if there is none.

Maps linked by `.cmapc` go through steps 2 and 3 when the world loads, installed but not entered (the assembly check in step 1 is not needed: these maps belong to the mod that registered them). See [Connections.md](Connections.md).

### Files written

- `<key>.tmap` and `<key>.tmap.cl-map`: the map itself and its ownership marker. The marker records `CradleLoader.Map owned TMAP v1`, the key and the SHA-256 of the last written content;
  when the file content does not match the record (changed by something else, e.g. a game update brought a map with the same name), it is no longer treated as CradleLoader's file and is neither overwritten nor deleted.
- `<key>.cmd` and `<key>.cmd.cl-map`: the map script and its marker.
- `__m2d_list.dat`: keys are only appended.

When the marker of a same-named file does not match, CradleLoader throws `IOException` and does not overwrite. When the script becomes empty, only the `.cmd` it wrote itself is deleted.

`MapAPI.CreateAndEnter(MapDraft)` also goes through a map change but writes no marker; it refuses when the key is already in the list or a `.tmap` already exists.

## Map keys

- Only ASCII letters, digits, `_`, `-`, `.`; the first character cannot be `.`; at most 255 bytes in UTF-8.
- Cannot share a name with a vanilla map. A vanilla `.tmap` or `.csv` with the same name makes the write throw `IOException`. To change a vanilla map, use `MapAPI.Replace.Map` (see [Replace.md](Replace.md)).
- On entering a map, the game also uses `m2d/___whole_map_list.dat` to find the world map the map belongs to. `%HEADER` is a prefix match of `^_*` plus the name, `%REG` is an unanchored regex. If a map's key matches a rule, has no corresponding world map area (`WMItem`), and its comment has no `wholemap_pos`, the game logs a `wholemap_pos` error (`WholeMapItem.initS`).
- To avoid it: use a mod prefix for the key (e.g. `mymod_room`) and do not start it with a vanilla `%HEADER` name. `%REG` rules have to be checked against the game's `___whole_map_list.dat`, which is not in the repository.
- When it cannot be avoided, write a line `wholemap_pos <world map key>..<marker>` in the `.cmap`'s `comment`, pointing at an existing icon position on the world map. If that position cannot be found, an error is still reported (`getSpecialPosition`).

## Debugging

Open the mod console (see [DevConsole](../DevConsole/README.md)); the **Map** page of the Debug window has two tabs.

- **Map Export**: exports the current map as a PNG, by default to `CLCaptures/<map key>.png` under the game folder. Can optionally include the player, NPCs and enemies, expand the bounds, and toggle each layer.
- **CMap Debug**:
  - Registered `.cmap`s: whether it is the current map, whether it is loading. Can Reload and enter, or copy the XML.
  - Connections: registered maps, whether installed in this world, directed routes, and skipped links with reasons.
  - Replacements: each replacement rule's key, owner, priority, state (Active, Shadowed, Disposed), whether it replaces the script, and the latest error.
  - Custom elements: registered element kinds, and the elements on the current map.
  - C# map events: each binding's trigger, marker, owner, hit count and latest error.

## Limitations

- Width and height 1 to 2340 tiles. Keys, layer names and marker keys at most 255 bytes (UTF-8); comments and marker commands at most 65535 bytes.
- Exactly one key layer per map. `image` of chip and picture cannot be empty. Chips with `flip` cannot have `opacity="0"`.
- At most 255 image folders per map. Each mod image takes a folder of its own, and each vanilla folder counts as one too.
- `LoadAndEnterCmap` and `Replace.Map` can only be called on the main thread, and `LoadAndEnterCmap` also requires that the game world has been entered. Calling again while the same key is loading throws.
- Connection graphs and `[CLCmap]` registrations are scanned only once at startup. Restart the game after changing them.
- The `.tmap` and `.cmd` files CradleLoader writes stay in the game folder; only the `.cmd` it wrote itself is deleted when the script becomes empty.

## Other topics

- [Connections.md](Connections.md): `.cmapc` connection graphs, rules for edge exits and doors.
- [Scripts.md](Scripts.md): C# map events (`[CLMapEvent]`, `MapAPI.Scripts.On`) and writing `.cmd`. For event commands themselves see [doc/Event/README.md](../Event/README.md).
- [Elements.md](Elements.md): custom map elements (`[CLMapElement]`).
- [Replace.md](Replace.md): replacing vanilla or custom maps with `.cmap` (`MapAPI.Replace.Map`).
