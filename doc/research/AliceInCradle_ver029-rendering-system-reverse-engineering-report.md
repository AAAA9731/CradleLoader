# *Alice in Cradle* Windows ver029 Rendering System Reverse-Engineering Report

> Target: `D:\AliceInCradle Win ver029\AliceInCradle_ver029`  
> Product version: `0.29j`  
> Unity version: `2022.3.62f2 (7670c08855a9)`  
> Analysis date: 2026-08-16  
> Nature of the report: static reverse engineering, Unity asset unpacking and cross-checking of the release build; not an audit of the original Unity project.

## 1. Summary of Conclusions

This game is not a typical Unity 2D project that "mainly relies on the URP 2D Renderer, SpriteRenderer and Unity ParticleSystem". Its actual structure is:

1. **URP handles the platform-level camera lifecycle and hooks up the final color/depth targets**;
2. **The game's own `MeshDrawer + ICameraRenderBinder + ValotileRenderer` system handles most of the actual drawing, sorting and compositing**;
3. Maps, characters, lights, water, particles, event portraits, text and UI make heavy use of CPU-generated meshes, output through `Material.SetPass`, immediate-mode `GL` drawing, or a small amount of `Graphics.DrawMesh`;
4. The world image is first composited from multiple cameras and RenderTextures on an internal 16:9 canvas of about `1296×736`, then exported through the `ForFinalRender → FinalRendered → GUI` chain;
5. Pixel stability comes from a fixed 64 PPU, integer pixel scaling, projection matrix snapping, Point filtering and quantized zoom working together;
6. "Lighting" is mainly a low-resolution colored light texture composited with the scene color, not Unity's real-time light/shadow system;
7. Water is not just a transparent texture but a screen-space composite that samples the background, main scene, borders, characters, lighting and noise textures;
8. Post-processing is a custom system independent of URP Volumes, with 32 logical channels that can affect the image, camera, time scale, rain amount and audio at the same time;
9. The performance strategy clearly targets "lots of 2D content + low-resolution pixel art": static map mesh batching/baking, dirty-flag rebuilds, camera culling, a RenderTexture pool, material caching, low-resolution lighting and a Bloom pyramid.

In one sentence: **this is a hybrid engine that uses Unity/URP as host and cross-platform backend, with the real 2D renderer written in the game code.**

## 2. Scope, Method and Confidence

### 2.1 Work Performed

- Full inventory of the release folder, engine version, Managed assemblies, startup config and StreamingAssets;
- Full decompilation of the current version of `Assembly-CSharp.dll` and `unsafeAssem.dll`;
- Parsing of the main asset files and all `.dat` UnityFS AssetBundles;
- Export of Shader names, properties, SubShader/Pass state and recoverable compiled text;
- Export of Materials, MonoBehaviours, ProjectSettings, Tags/Layers, BuildSettings and the object index;
- Cross-tracing of call relationships from both ends: camera creation, camera callbacks, map drawing, character tickets, lights, water, effects, UI and final compositing;
- Automated statistics on class reference coverage, the asset list and the Shader list.

### 2.2 Evidence Levels

This report uses the following markers:

- **[Code fact]**: direct control flow or constant evidence exists in the decompiled code;
- **[Asset fact]**: given directly by Unity serialized objects, AssetBundles, Manifests or Shader records;
- **[Inference]**: derived from several code/asset facts together;
- **[Needs runtime check]**: the static release build cannot prove the actual per-frame enabled state.

The core camera graph, internal sizes, layers, Stencil, Material/Shader names, and the map and character drawing paths are all high-confidence. Which Dungeon subclass a given map actually uses, which post effects are enabled in the same frame, and the exact peak VRAM are runtime state, and this report does not present them as certain values.

### 2.3 Unpacking Completeness

Total scanned:

| Item | Count |
|---|---:|
| Unity asset files/Bundles | 387 |
| Serialized objects | 5,868 |
| `.dat` UnityFS Bundles | 378 (about 251.6 MiB) |
| Bundle Manifest | 370 |
| Map `.tmap` | 476 |
| Command script `.cmd` | 968 |
| Texture2D | 267; 253 exported as PNG |
| Recovered Shader records | 222 |
| Successfully parsed Materials | 23 |
| MonoBehaviour | 496 |
| Decompiled C# files | 1,651, about 601,893 lines |

There are 10 UnityPy type tree compatibility errors: 6 Shaders (length mismatch at the end of the compiled data) and 4 Korean font Materials (missing type tree). Each is recorded in `errors.json`. The Shader Manifest, the Shader names in code and the other 222 Shaders are enough to cover the main rendering architecture, but this does not justify claiming a byte-level 100% lossless recovery.

## 3. Release Build and Graphics Backend

### 3.1 Basic Configuration

| Item | Result | Evidence |
|---|---|---|
| Engine | Unity 2022.3.62f2 | Player/Bundle version string |
| Scripting backend | Mono | `MonoBleedingEdge`, Managed DLLs | 
| Render pipeline | Universal Render Pipeline | `UniversalRenderPipelineAsset`, RendererData |
| Color space | Gamma | `m_ActiveColorSpace = 0` |
| HDR | Off | Player/Graphics Settings |
| Multithreaded rendering | On | `m_MTRendering = true` |
| Target frame rate | 60 | `IN.targetFrameRate` runtime code |
| VSync | Off | The only Quality level has `vSyncCount = 0` |
| MSAA | Off | `antiAliasing = 0` |
| Unity real-time shadows | Off | `shadows = 0` |
| Pixel Light | 0 | `pixelLightCount = 0` |
| Dynamic batching | On in build flags | BuildSettings |

The default window in PlayerSettings is `1024×768`, but this is not the logical resolution of the rendered game content. The game code fixes `IN.w = 1280`, `IN.h = 720`, `ppu = 64`, and computes the effective 16:9 area and black bars inside the outer window.

### 3.2 URP Assets

The release build contains three RendererData assets:

- `URP_Renderer_Game`: 2D RendererData;
- `URP_Renderer_TTR_Forward`: Universal Forward RendererData;
- `URP_Renderer_UI`: 2D RendererData.

Two custom Renderer Features named `OnRenderImageLikeFeature` / `CustomRenderPassFeature` are also registered. Their custom Pass is inserted at `AfterRenderingPostProcessing`.

This is easy to misread: **the presence of the URP 2D Renderer does not mean the game's main lighting is done by URP 2D Lights.** Code evidence shows the game's lighting is mainly its own low-resolution RT and compositing Shaders; Unity Quality also turns off real-time lights and shadows.

## 4. Overall Architecture

```mermaid
flowchart LR
    A["Map data / PXL / Spine / fonts / particle scripts"] --> B["CPU mesh generation: MeshDrawer"]
    B --> C["Static map batches MdMap"]
    B --> D["Character tickets M2RenderTicket"]
    B --> E["EffectMeshManager"]
    B --> F["TextRenderer / events / UI"]
    C --> G["ICameraRenderBinder / ValotileRenderer"]
    D --> G
    E --> G
    F --> G
    G --> H["Multiple orthographic Cameras and RenderTextures"]
    H --> I["Light / background blur / border / character / water compositing"]
    I --> J["ForFinalRender source image"]
    J --> K["PostEffect and Bloom interrupters"]
    K --> L["FinalRendered full-screen export surface"]
    L --> M["GUI Camera + UI + 16:9 black bars"]
    N["URP Camera callbacks and color/depth targets"] --> G
    N --> K
```

### 4.1 The Boundary Between URP and the Custom Renderer

After URP post-processing ends, `CustomRenderPassFeature` takes `cameraColorTargetHandle.rt` and the depth RT and hands them to `CameraBindingsBehaviour`. The latter subscribes to `RenderPipelineManager.beginCameraRendering/endCameraRendering` and runs the pre- and post-Binders respectively.

Binders are sorted by `getFarLength()` in descending order. Binders that read and write the screen ping-pong between two swapped RenderTextures so that source and target are never the same. The main camera can hook directly into the URP color/depth targets; sub-cameras use their own `targetTexture`.

So here URP acts more like:

- a camera scheduler and platform backend;
- a provider of color/depth targets;
- a host for inserting custom Passes;
- a provider of a few standard resources and compatibility Shaders.

The actual content drawing, Z order, screen sampling and final composition are mostly decided by the game code.

## 5. Coordinates, Pixels and Final Display

### 5.1 Fixed Logical Canvas

`IN` defines:

- Logical width and height: `1280×720`;
- `PPU = 64`;
- World unit conversion: `1/64`;
- Camera safety margin: the main RT uses `(1280+16) × (720+16)`, i.e. a base of `1296×736`;
- `pixel_scale` can go as low as `0.25`.

The extra 16 pixels leave room for screen shake, zoom, confusion rotation and edge sampling, so the edges of the final image rarely show through.

### 5.2 PerfectPixelCamera

The mechanism of `PerfectPixelCamera` is not simply setting up a `PixelPerfectCamera` component:

1. Forces an orthographic camera;
2. Computes the screen ratio at 64 PPU;
3. Uses an integer `pixel_scale` for RenderTexture scenes;
4. Snaps the camera position to a `1 / (pixel_scale × 64)` grid;
5. Uses an offset orthographic projection matrix to remove sub-pixel jitter;
6. Uses orthographic transparency sorting.

`M2Camera.fixScaleFloat` also quantizes the zoom to discrete values compatible with the internal height. The final export texture uses Point when pixel scaling is an integer and the camera ratio is at least 1, and switches to Bilinear otherwise, to avoid severe aliasing/jitter from non-integer scaling.

### 5.3 Window and Black Bars

`getCameraRectForApp` always computes a 16:9 effective rectangle. The area outside the logical canvas is covered by a black doughnut mesh. So the 4:3 default window does not stretch the game content; it is letterboxed/pillarboxed instead.

## 6. Main Camera Graph and Per-Frame Pipeline

### 6.1 Common Main Chain

`M2Camera.initBufferScreen/initCameraFinalize/RenderWholeCamera` form the backbone:

1. Create the internal color RT, usually `(IN.w+16)×(IN.h+16)×pixel_scale`, Point, Mirror;
2. Build the orthographic sub-cameras the map needs;
3. Merge ordinary camera output into the source camera's Binder, or render it to separate RTs;
4. The source camera outputs to the `ForFinalRender` layer;
5. The `FinalRendered` camera samples the source RT through a full-screen mesh;
6. Post-processing can be inserted at the source image stage or the final image stage;
7. The final mesh is handed to the GUI layer, where camera offset, screen shake, zoom, rotation and opacity are applied together.

`RenderWholeCamera` explicitly triggers cameras and Binders and flushes GL at key points, instead of relying entirely on Unity's automatic camera order.

### 6.2 Typical DungeonBright Multi-Pass Graph

Different Dungeon subclasses can override materials and colors, but `DungeonBright` gives the most complete and representative graph:

| Pass | Content | Resolution/format | Purpose |
|---|---|---|---|
| `LightCamX` | Custom circle/icon lights | 1/8 width and height, ARGB32 | Scene light texture |
| `DCBack` | `ChipsSubBottom` | Full/configured ratio | Underwater/background sampling |
| Base cache | Main background | 1/4, ARGB4444 | Cheap background input |
| `MainBlured` | BrightCacheRenderer output | RG16 | Brightness/blurred background |
| `DCMain` | Map main layer | Full resolution | Map body |
| `DCMover` | `MoverRender` | Full resolution | Separate input for characters/dynamic objects |
| `DCBorder` | `ChipsForBorder` | 1/2 | Water edge/outline/border input |
| `DCMainRendered` | Main image + lights + dynamic layer | Internal main RT | Scene entering the final chain |
| Final source | `ForFinalRender` | Internal main RT | Post-processing input |
| Final export | `FinalRendered` | Screen export | Below camera effects and UI |

Main dependencies:

- `M2d/ImageWithLight`: `MainTex + LightTex + MoverTex`;
- `M2d/ImageWithLightAndBright`: adds `BlurTex`, rain amount, night color and effect variables;
- `M2d/WaterInBright`: takes `DCBack`, `DCMain`, `DCBorder`, `DCMover`, `LightTex` and `NoiseTex` together;
- `M2d/BorderLight`: border RT + light RT;
- chip background/top materials share the low-resolution `LightTex`.

### 6.3 The Dungeon Subclass Family

The main environment subclasses found include Forest, ForestHiroba, ForestInTree, Grazia, Glacier, the House series, Mount, Sacred and Sea. They reuse the camera graph but can override:

- water and background Shaders;
- the environment's main color, base color and night color;
- rain amount and effect variables;
- which camera layers to enter;
- water reflection and special scenery compositing.

This shows that "level art style" is mainly done through data-driven color containers and material variants, not by setting up a new set of Unity Scene cameras for each map.

## 7. Drawing Core: MeshDrawer, Binder and Valotile

### 7.1 MeshDrawer

`MeshDrawer` is the central abstraction of the whole system, a single file of about 6,200 lines. On the CPU side it maintains:

- vertices, colors, UV/UV2/UV3;
- triangle indices and multiple SubMeshes;
- the Material list and render queues;
- procedural primitives such as rectangles, circles, polygons, lines, gradients and rounded boxes;
- conversion of PXL frames/layers into meshes;
- Mesh upload or immediate-mode GL drawing paths.

584 decompiled files reference `MeshDrawer`, which shows it is not a local utility but the game's rendering API itself.

### 7.2 ICameraRenderBinder

A Binder is the interface for "attaching a piece of custom drawing to a camera":

- `getFarLength()` expresses the global order;
- it receives the camera projection container;
- it can rebuild meshes when the camera zoom changes;
- it can choose plain drawing, RenderTexture input or screen ping-pong;
- lights, water, dark curtains, characters, map effects and post-processing all enter cameras as Binders.

This ordering bypasses Unity's single SortingLayer. The release build in fact has only the `Default` SortingLayer; the real layering comes from the combination of Unity Layers, camera culling masks, Mesh Z, Binder far length and Blend/Stencil.

### 7.3 ValotileRenderer

When enabled, `ValotileRenderer` turns off the original `MeshRenderer`, calls the material Pass directly for each SubMesh of the `MeshDrawer`, and outputs through `BLIT.RenderToGLImmediate...`. It supports:

- binding to a custom camera or the GUI camera;
- SubMeshes and MaterialPropertyBlock;
- NDC bounds culling;
- Z/far sorting;
- alias/proxy;
- falling back to a plain MeshRenderer when disabled.

It solves three requirements that ordinary Unity Renderers struggle to meet at once in a pixel game: strict ordering, low-level GL control, and the compatibility of being able to switch back to a regular Renderer.

## 8. Map Rendering

### 8.1 Static Layer Structure

The main map batches built by `Map2d.prepareMeshDrawer` include:

- Chip: `B / G / T / L / TT / LT`;
- Gradation: `U / B / G / T`;
- `UCol`;
- `Water`.

Each batch's Unity Layer, Z and Material are decided by the current Dungeon. `M2MeshContainer` manages these `MdMap` objects and can switch between the plain MeshRenderer and Valotile paths.

### 8.2 Incremental Rebuild

Map updates use bitmask dirty flags: only the affected MeshDrawers are uploaded again. Animated/redrawable Chips also check camera visibility first, to avoid off-screen updates.

### 8.3 Static Map Simplification/Baking

`MdMap` can merge static chunks that are not interactive and not rearrangeable into a pooled MeshDrawer, further bake them into a Point-filtered ARGB32 RenderTexture with exact bounds, and then show it as a single quad; the variable parts keep separate SubMeshes.

This amounts to a runtime 2D chunk cache:

- fewer duplicate vertices and draw calls;
- pixel edges are kept;
- maps/layers are invalidated independently;
- local clearing, shadows and dynamic overlays are allowed.

The cost is RT allocation and re-baking spikes on map changes or large-scale edits.

## 9. Characters, Enemies and Dynamic Objects

### 9.1 Separate Mover Pass

`M2MovRenderContainer` splits dynamic objects into four groups, managed with `M2RenderTicket`:

- mask/back;
- buffer/main: `BUF_0/1/2`, `PR0/1/2`, entering the dedicated `MoverRender` RT;
- top;
- CM.

The full order enum also includes `MASK_B/G/T`, `N_BACK0/1`, front and back effect layers, `N_TOP0/1/2` and `CM0/1/2`. Characters can therefore be sampled separately by water, lighting, masks and foreground, instead of being just a Sprite on the final image.

### 9.2 M2RenderTicket

Each ticket contains a draw callback, order, material/mesh, visible range and dirty state. At execution:

- camera coverage is checked first;
- the mesh is rebuilt within a frame only when necessary;
- SubMeshes and material Passes are iterated;
- drawing goes through the GL projection;
- the plain GameObject/MeshRenderer can stay off.

Most animation comes from PixelLiner/PXL frames. `M2PxlAnimator` converts PXL layers, anchors and flips to world coordinates at 64 PPU; complex skeletal animation for enemies or UI portraits can use Spine.

## 10. Lights, Dark Areas and Bloom

### 10.1 Low-Resolution Lighting

`M2Light` has a default radius of 60 and uses `EffBlurCircle245` to generate a feathered rectangular light spot. A light can follow a Mover, with position smoothing, show/hide delays, color and RGB alpha, and is culled against camera coverage first.

`CameraRenderBinderLight` draws all map lights into `LightCamX`. In a typical Bright Dungeon the light RT is 1/8 of the main image in width and height, i.e. about 1/64 of its pixel count; it is then smoothly upscaled by bilinear sampling. This is a very cheap approach and well suited to soft light in pixel art.

### 10.2 Global Dark Curtain

`M2DarkRenderer` uses `M2d/WholeDarkArea` to sample the light texture and draws a dark layer over the whole `1296×736` area; entering/leaving a map fades in/out over 20/70 frames. When the camera zooms out, a black doughnut is added so nothing outside the safety margin shows.

### 10.3 Environment Color Grading

`DungeonBright.fineMaterialColor` updates the map, background, border, water and character compositing materials from `DgnColorContainer`, `night_level`, `rain_level` and `effect_variable0`. Lighting is not a single multiplication; it takes part in color reconstruction together with white/dark mapping, the background brightness cache and rain parameters.

### 10.4 Custom Bloom

The flow of `Kayac.LightPostProcessor`:

1. Extract brightness above a threshold from the source image;
2. Build up to 7 levels of downsampled rectangles starting from `bloomStartLevel` (default 2, i.e. 1/4);
3. Horizontal Gaussian blur;
4. Vertical Gaussian blur;
5. Combine levels by `bloomStrengthMultiplier`;
6. Composite with the original image, optionally applying color offset, scale and saturation.

Multiple levels are packed into three atlas RTs (`bloomX/bloomXY/bloomCombined`), avoiding a separate RT per level. The default is ARGB32, with ARGB2101010 as an option when the hardware supports it. Sampling of the original scene stays Point; Bloom textures use Bilinear.

## 11. Water, Waterfalls and Reflections

There are at least three related paths for water:

1. `CameraRenderBinderWater` draws the map water mesh; the main map uses GL, SubMaps can use `Graphics.DrawMesh`;
2. `M2CImgDrawerWater/WaterFall` generates the water surface top edge, additive highlights and waterfall meshes; the waterfall material receives the camera position;
3. `CameraRenderBinderWaterSurface` samples the finished scene from `getFinalizedTexture()`, draws the water reflection band, and rebuilds dynamically by water surface height.

`M2d/WaterInBright` on the Bright path has all of these at once:

- background `MainTex/ChipTex`;
- the main scene;
- water edge/border;
- the Mover mask;
- LightTex;
- NoiseTex;
- Stencil 30;
- an 8-pixel screen margin.

This makes possible characters being occluded when entering water, background refraction/distortion, lighting changes, water edge outlines and front/back layering. LAVA/SEA also switch appearance through a Shader keyword and `_LavaCol`, and add one-shot particles on top.

## 12. Shader and Material System

### 12.1 Asset Statistics

The 222 successfully recovered Shaders grouped by namespace:

| Group | Count | Main use |
|---|---:|---|
| `Hachan/*` | 85 | General GDT, Mesh, font, Stencil, Blend variants |
| `Hidden/*` | 49 | URP internal Shaders, the four custom Bloom Shaders |
| `M2d/*` | 28 | Map, lighting, background, water, border, gradient |
| `nel/*` | 16 | Game-specific visual effects |
| `poste/*` | 15 | Status/combat post-processing |
| `GuineaLion/*` | 8 | Book/3D minigame assets |
| `Buffer/*` | 7 | Copy, depth, rotation, clear |
| Other | 14 | PixelLiner, Sprites, Spine, URP, etc. |

Core map Shaders include `BasicMapWithLight`, `ImageWithLight`, `ImageWithLightAndBright`, `WaterInBright`, `WaterReflectionSurface`, `BorderLight`, `WholeDarkArea`, `SubMapBlending`, `DissolveFade` and others.

Game-specific effects include Frozen, Stone, ConfuseCurtain, RakuraiGlitch, BlackHole, ShieldBlurBehind, LiquidDigit, firewall and noise dissolve, plus `poste/*` Shaders such as HP/MP, burst, flash, sepia, gas, worm and shotgun.

### 12.2 Material Factory and Blend Variants

`MTRX` loads and caches Shaders/Materials from `mti_shader.dat`. The cache key includes `stencil_ref` and the Shader. `BLEND` does not just change one set of `_SrcBlend/_DstBlend`; many modes directly pick a different Shader variant: Normal, Add, Sub, Mul, Mask, Stencil and so on.

Some Blend types also stabilize sorting with tiny Z offsets; for example mask, sub, mul and add use different offset directions. Since much of the drawing is `SetPass + GL`, these material states are the actual pipeline state; looking only at which Renderer is attached to a GameObject is not enough.

### 12.3 Limits of Compiled Shaders

The release package stores Unity's compiled Shader serialized data. Properties, SubShaders/Passes, keywords, Blend/Stencil/Z state and platform programs can be recovered, but usually not the original author's HLSL file structure, comments, ShaderGraph node names or source before macro expansion. This report calls them "recovered Shader descriptions", not "original Shader source".

## 13. Particles and General Effects

The game does not rely on Unity ParticleSystem for its combat effects; it uses its own system instead:

- `Effect` manages a pool, with a typical capacity limit of about 240;
- `EffectItem` resolves/caches `fnRunDraw_<title>` by title, or calls a particle definition;
- `EffectMeshManager` groups by material, title and top/bottom and reuses MeshDrawers;
- `EfParticle` describes as data the count, lifetime, position, velocity, rotation, color, gradient, Blend, layer and PXL frames;
- camera culling, quality levels, UI time scale and world time scale are supported.

The upside is that particles stay fully consistent with map Z, Stencil, water, the Mover RT and game time; the cost is that CPU mesh building and custom script interpretation concentrate on effect burst frames.

## 14. Post-Processing System

`POSTM` defines 32 logical channels:

| Category | Channels |
|---|---|
| Health/resources | `HP_REDUCE`, `MP_REDUCE`, `MP_ABSORBED` |
| Combat/status | `WORM_TRAPPED`, `THUNDER_TRAP`, `BURST`, `SHOTGUN`, `STONEOVER`, `GAS_APPLIED` |
| Scene/event | `SUMMONER_ACTIVATE`, `ENEMY_OVERDRIVE_APPEAR`, `MAGIC_DEVICE_ACTIVATE`, `MAGICSELECT` |
| Screen effects | `WHOLERIPPLE`, `FLASH`, `JAMMING`, `POST_BLOOM`, `IRISOUT`, `SEPIA`, `GO_CLOSE_EYE` |
| Camera/time | `TS_SLOW`, `ZOOM2`, `ZOOM2_EATEN`, `HEARTBEAT`, `CONFUSED_CAMERA` |
| Environment/global | `RAIN`, `M2D_VAR_0`, `FINAL_ALPHA` |
| Audio link | `SND_VOLUME_REDUCE`, `BGM_LOWER`, `BGM_WATER` |
| Other | `LAYING_EGG` |

The system has three kinds of executors:

- `PEMaterial`: screen mesh + post-processing material;
- `PEInterrupt`: camera interrupter, e.g. the LightPostProcessor Bloom;
- `PESpecial`: time, zoom, confusion rotation, rain amount, final alpha and audio parameters.

Within a frame, all PostEffectItems are aggregated using the `MINMAX/ADD/SCREEN/MUL` strategies, then the map time scale, camera ratio, rain/environment variables, volume and final opacity are written back in one go. Material effects with `top_flag >= 2` require swapping the source/target RT, forming true full-screen feedback rather than simply overlaying a semi-transparent Quad.

The `posteffect_weaken` setting limits/weakens simultaneously active effects; it is a degradation hook for readability or performance.

## 15. UI, Text, Event Portraits and Spine

### 15.1 UI Camera and Layers

The final world image is handed to the GUI Camera; the main UI lives in Unity Layer 25 `GUI`; Layer 5 `UI` is still used for Unity UI/scene objects. The assets contain many RectTransforms/CanvasRenderers, but complex in-game interfaces still widely use `MeshDrawer + ValotileRenderer`.

### 15.2 Custom Text

`TextRenderer` is not TextMeshPro. It reads `CharacterInfo` from the Unity Font dynamic glyph texture, builds each character as a MeshDrawer Quad, and supports:

- word wrap, alignment, letter spacing, line spacing, monospace;
- outline Shaders;
- Ruby annotations;
- HTML-style tags and inline PXL icons;
- gradient/style SubMeshes;
- Stencil clipping and scroll areas;
- listening for font texture rebuilds and redrawing automatically.

`FontStorage` caches materials by font, outline color and StencilRef. The release assets include Cabin Condensed, Logo Type Gothic, Utsukushi and Moby, plus additional Chinese/Korean font Bundles.

### 15.3 Stencil-Driven UI/Event Masks

Important Stencil constants include:

| Use | Value |
|---|---:|
| Parameters/hints | 10 |
| KeyConfig | 11 |
| MP Egg | 12/13 |
| HUD | 14 |
| Cut-in | 20 |
| Water | 30 |
| Message | 58 |
| Event | from 70, offset by layer/number |
| Item Move | 170 |
| UI Box | 180/200 |
| Game UI | 225/230/239 |
| M2D Effect | 250/251/252 |

`EvDrawer` generates a StencilRef for each event layer and object number, and draws the fill, image, Fader and buffer texture separately. Portrait switching, mask fade-ins, dialog box clipping and event layering therefore do not depend on the hierarchy of Unity UI Masks.

### 15.4 PXL and Spine

- Maps and most frame-by-frame animation use PixelLiner/PXL;
- `M2ImageAtlas` reads `MapChips/*.pxls` and external textures asynchronously, replaces PXL external PNGs, and packs the needed layers into a runtime atlas;
- UI Pictures and some enemies use Spine;
- `UIPictureBodySpine` manages skins, animations, events, Stencil and materials;
- `UIPicture` can composite Spine output with MeshDrawer, deformation effects and Valotile filters;
- Spine events can also trigger particles and UI state changes.

This is a dual animation pipeline: "mainly pixel frame-by-frame animation, with skeletal portraits/special enemies as a supplement".

### 15.5 Textures and Large Atlases

Of the 267 Texture2Ds, the 253 non-empty textures were decoded to PNG; the other 14 are `0×0` dynamic font texture placeholders, not decoding failures. Filter modes are 111 Point and 156 Bilinear, matching the dual path of "characters/maps keep pixel edges, portrait/event atlases allow smooth sampling".

The assets contain several large `8192×8192` or `4096×8192` atlases, mostly event images, the dojo and large enemies; main character atlases are commonly DXT-compressed with Point, and some event images use Bilinear. The exported PNGs total about 374.9 MiB; this is the on-disk size after lossless decoding, not the runtime VRAM or the compressed Bundle size.

## 16. Layers, Camera Masks and Sorting

Render-related Unity Layers defined in the release build:

| ID | Name | Role |
|---:|---|---|
| 4 | Water | Water |
| 5 | UI | Unity UI/scene UI |
| 9 | ChipsUCol | Visible layer for map collision/special Chips |
| 10 | ChipsSubBottom | SubMap bottom layer |
| 11 | Chips | Map body |
| 12 | ChipsForBorder | Border input |
| 13 | ChipsRendered | Composited map |
| 14 | ChipsSubTop | SubMap top layer |
| 15 | ChipsBuffer | Map cache |
| 16 | ChipsEffect | Map effects |
| 18 | M2DLight | Lights |
| 20 | MoverRender | Character/dynamic object RT |
| 21 | BorderRendered | Composited border |
| 23/24 | Enemy/EnemySelf | Enemy logic/visible layers |
| 25 | GUI | Final GUI |
| 27 | ForFinalRender | Final post-processing source |
| 28 | FinalRendered | Final exported image |

The real order comes from five layers of rules stacked together:

1. Camera culling mask;
2. Camera/RT dependency order;
3. Binder `far length`;
4. Mesh Z and tiny offsets;
5. Material Blend, ZTest/ZWrite and Stencil.

Looking only at the Hierarchy or SortingLayers cannot reconstruct this game's draw order.

## 17. Asset Loading and Lifecycle

### 17.1 Bundle Organization

StreamingAssets uses many UnityFS `.dat` files, and Manifests in the same folder expose asset paths. Shaders are split into at least:

- `mti_shader.dat`: general Hachan/Buffer/font/mesh Shaders;
- `mti_shaderm2d.dat`: map, light, water and background Shaders;
- `mti_shadernel.dat`: game-specific and post-processing Shaders.

Other Bundles are split by font, books, minigames, PXL/Spine, maps or character assets. `MTI` is the unified loading layer; it enumerates the Shaders in a Bundle and indexes them by `shader.name`.

### 17.2 Atlases and Async Loading

`M2ImageAtlas` supports:

- async loading of PXL characters;
- deferred replacement of external PNGs;
- required Poses first;
- on-demand preparation of map Chip folders;
- fixing up UVs together after the atlas grows;
- a white 4×4 base block;
- drawing caches for blurred images/dropped items.

This lets the release build keep map assets fragmented while converting them at runtime into a texture layout better suited to batching.

### 17.3 RenderTexture Pool

`RenderTexturePool` pools by width, height, depth and format; `Pop` reuses, `Release/releaseAll` only rewinds the cursor, and only the final `dispose` destroys. Map cameras, temporary post-processing and caches can all avoid creating RTs every frame.

Note: LightPostProcessor maintains its own resident RTs and does not go through the same general pool; size changes rebuild the Bloom resources.

## 18. Performance Design and Potential Bottlenecks

### 18.1 Confirmed Optimizations

- A fixed low-resolution pixel art target, avoiding high-resolution world rendering;
- 1/8 lighting, 1/4 background cache, 1/2 border;
- Static map mesh batching and RT baking;
- Bitmask dirty updates for maps;
- Camera culling for animated Chips, lights and character tickets;
- Pooling of MeshDrawers, EffectItems, particles, Materials, Stencil Materials and RTs;
- Bloom levels packed into an atlas;
- Point for the original image, Bilinear only for low-resolution textures that need smoothing;
- Avoiding duplicate generation of character meshes within a frame;
- The Quality level turns off MSAA, shadows, real-time reflections, anisotropic filtering and Soft Particles.

### 18.2 Risks and Hot Spots

1. **CPU mesh generation**: combat effects, rich text, event portraits or large-scale map dirty updates rebuild vertices/indices in bursts;
2. **Immediate-mode GL and SetPass**: custom ordering costs more state switches; fragmented materials add CPU/driver overhead;
3. **Bandwidth from many RTs**: a Bright Dungeon keeps the background, main image, characters, border, lights, final source and Bloom at the same time; at higher pixel scales bandwidth/VRAM grows quickly;
4. **Stacked full-screen post-processing**: multiple `top_flag >= 2` effects add ping-pong blits;
5. **Dynamic Font atlas**: new characters trigger a Unity Font texture rebuild, and all listening text may be redrawn;
6. **Window/resolution changes**: the main RT, camera caches and Bloom RTs may all be rebuilt at once;
7. **Gamma + ARGB4444/RG16**: this is a deliberate low-cost art path, but color precision is limited and strong gradients may show banding;
8. **Limited benefit from the regular SRP Batcher**: heavy `SetPass + GL` use and dynamic material state bypass the regular Renderer batching path.

### 18.3 Suggested Runtime Checkpoints

If performance measurements are needed later, capture these first:

- CPU: `MeshDrawer` rebuilds, `EffectMeshManager`, `TextRenderer.Redraw`, `M2RenderTicket.Draw`;
- GPU: `WaterInBright`, `ImageWithLightAndBright`, the four Bloom Passes, consecutive PostEffect ping-pong;
- VRAM: all RTs before and after a main image pixel_scale change;
- Draw/SetPass: five kinds of frames: ordinary scenes, rain, entering water, combat effect peaks and event portraits;
- Resolution switching: RT rebuild spikes and GC;
- Fonts: texture rebuilds when Chinese/Korean characters first appear.

## 19. Extension Points and Modification Risks

### 19.1 Relatively Safe Extension Points

- Adding `POSTM` channels or `PEMaterial` material effects;
- Adding clearly named Shaders within the existing `mti_shaderm2d/mti_shadernel` loading system;
- Adding a Binder with a non-conflicting `far length`;
- Overriding colors, materials and camera layers in a Dungeon subclass;
- Adding data-driven particles to the Effect system;
- Reusing the Stencil/Blend material cache of `MTRX`.

### 19.2 High-Risk Modifications

- Changing `IN.w/h/ppu`: affects camera projection, UI, map unit conversion, water sampling, Stencil meshes and many hard-coded safety margins;
- Changing Layer IDs: the code mixes `LayerMask.NameToLayer` with dependencies on fixed meanings;
- Replacing all Valotile with MeshRenderer directly: changes strict ordering, SubMesh Passes and screen sampling timing;
- Turning on HDR/Linear: existing color constants, ARGB4444 caches and Gamma color grading results would change;
- Changing Point/Bilinear arbitrarily: easily breaks pixel alignment or makes low-resolution RTs blocky;
- Reading and writing the same RT in place during PostEffect: the swap rules of CameraBindingsBehaviour must be followed.

## 20. Key Class Index

| Subsystem | Key classes |
|---|---|
| Global canvas/Stencil | `XX.IN` |
| Pixel camera | `GGEZ.PerfectPixelCamera` |
| URP hookup | `XX.CustomRenderPassFeature`, `XX.CameraBindingsBehaviour` |
| Camera abstraction | `XX.XCameraBase`, `XX.XCameraTx`, `m2d.CameraComponentCollecter` |
| World camera | `m2d.M2Camera` |
| Dungeon graph | `m2d.Dungeon`, `m2d.DungeonBright` and subclasses |
| Mesh core | `XX.MeshDrawer`, `XX.MultiMeshRenderer` |
| Custom drawing | `XX.ValotileRenderer`, `m2d.M2RenderTicket` |
| Map | `m2d.Map2d`, `m2d.M2MeshContainer`, `m2d.MdMap` |
| Dynamic objects | `m2d.M2MovRenderContainer`, `m2d.M2Mover` |
| Lights/dark areas | `m2d.M2Light`, `CameraRenderBinderLight`, `M2DarkRenderer` |
| Water | `CameraRenderBinderWater`, `CameraRenderBinderWaterSurface` |
| Bloom | `Kayac.LightPostProcessor` |
| Post-processing | `nel.POSTM`, `nel.PostEffect`, `PostEffectItem` |
| Effects | `XX.Effect`, `EffectItem`, `EffectMeshManager`, `EfParticle` |
| Text | `XX.TextRenderer`, `FontStorage` |
| Events/portraits | `evt.EvDrawer`, `TalkDrawer`, `nel.UIPicture` |
| PXL/Spine | `m2d.M2PxlAnimator`, `XX.SpineViewer`, `UIPictureBodySpine` |
| Materials/Bundles | `XX.MTRX`, `XX.MTI` |
| RT/GL tools | `XX.RenderTexturePool`, `XX.BLIT` |

## 21. Outputs and Review Entry Points

The outputs of this analysis are in:

- `.codex-work/render-audit/decompiled/Assembly-CSharp/`: decompiled game logic assembly;
- `.codex-work/render-audit/decompiled/unsafeAssem/`: decompiled low-level custom engine assembly;
- `.codex-work/render-audit/unpack/objects.csv`: all indexable objects;
- `.codex-work/render-audit/unpack/shaders.json`: Shader structure index;
- `.codex-work/render-audit/unpack/shaders/`: compiled text of 222 Shaders;
- `.codex-work/render-audit/unpack/materials.json`: Material index;
- `.codex-work/render-audit/unpack/textures.json`: size, format, Mip, Filter, Wrap and export path of 267 textures;
- `.codex-work/render-audit/unpack/textures/`: 253 decoded PNGs;
- `.codex-work/render-audit/unpack/meshes.json`: metadata of static Meshes in the release assets;
- `.codex-work/render-audit/unpack/monobehaviours.json`: MonoBehaviours and script mapping;
- `.codex-work/render-audit/unpack/project_settings.json`: Player/Graphics/Quality/Build/Tag settings;
- `.codex-work/render-audit/unpack/errors.json`: 10 objects that failed to parse;
- `.codex-work/render-audit/unpack/summary.json`: summary statistics.

Assembly SHA-256:

- `Assembly-CSharp.dll`: `C15AE0207DE38ACC80F055C219411B855BF8AE76B395234AEA046AAADB0248D9`
- `unsafeAssem.dll`: `CE3BB56B877313F62B9B1A20CF05D739AD09A13EB918CEDD991D5A910F79405D`

These hashes bind the conclusions of this report to the specific release files analyzed, making later diffs against newer versions easier.

## 22. Final Assessment

The rendering system of *Alice in Cradle* ver029 clearly has the traits of a "dedicated 2D engine": fixed pixel coordinates, procedural meshes, strict hand-made ordering, a multi-camera RT graph, low-resolution lighting, screen-space water, custom particles/text/post-processing, and mixed PXL/Spine animation. URP is a reliable host, but not the center of the architecture.

Its design focus is not general 3D quality, but stable pixels, complex occlusion, strong status effects and highly controllable combat/event presentation at a low GPU cost. The main engineering costs are CPU-side complexity, the maintenance cost of a non-standard rendering path, and strong coupling to the fixed resolution, Layers, Stencil, Pass order and material naming.
