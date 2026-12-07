# Alice in Cradle ver029 Particle/Effect System Analysis and API Design

## 1. Scope and Conclusions

The analysis target is `D:\AliceInCradle Win ver029 - BIE6\AliceInCradle_ver029`; the main and base assemblies were decompiled with `E:\dnSpy-net-win64\dnSpy.Console.exe`. The target version uses Unity `2022.3.62f2` with the Mono backend. This report covers ver029 only; after a game update the catalog must be regenerated and compatibility checked again.

The most important conclusion: the bulk of the game's visual effects is not Unity `ParticleSystem` or VFX Graph, but a custom system:

1. `.particle` text defines the base particle templates, composite playback timelines and attack afterimages.
2. `PTCThread` interprets composite timelines and handles waits, conditions, following, sounds, screen shake and spawned child effects.
3. `EfParticle` computes particle position, size, color, rotation and interpolation curves every frame and writes procedural meshes into `MeshDrawer`.
4. `Effect<T>/EffectItem` handle object pooling, lifetime, delay, updates and Mesh batches.
5. Full-screen post-processing, character tint/shake and persistent map effects are separate systems and cannot safely be reduced to ordinary particles.

The decompiled code of `Assembly-CSharp.dll` and `unsafeAssem.dll` contains no `ParticleSystem` or `VisualEffect` calls. Although the game ships `UnityEngine.ParticleSystemModule.dll` and `UnityEngine.VFXModule.dll`, the ver029 game logic does not use them.

## 2. Full Static Catalog

24 `Resources/Basic/DataParticle/*.particle` TextAssets were recovered from `resources.assets`, with 2,083 sections identified in total:

| Kind | Sections | Unique keys | Role |
| --- | ---: | ---: | --- |
| `SETTER` timeline | 839 | 837 | One complete presentation: particles, procedural effects, sounds, screen shake, waits, conditions and following |
| Particle template | 1,215 | 1,212 | A single repeatable procedural particle definition |
| `AGD` attack afterimage | 29 | 29 | Ribbon meshes and afterimages for weapon/limb trails |
| Total | 2,083 | 2,078 | 5 keys are defined twice; at load time the later definition overrides the earlier one |

Per-key catalogs:

- `catalog/AIC029-effect-assets.csv`: asset key, source, line number, render type, layer, referenced parameters, commands, dependencies and `%EF` calls.
- `catalog/AIC029-effect-code-usage.csv`: literal play sites and procedural drawers in C#.
- `catalog/AIC029-particle-renderer-types.csv`: registered custom particle renderers.
- `catalog/AIC029-effect-summary.json`: machine-readable summary.

The catalog script stores only metadata and does not copy the game's full particle script text into the repository.

### 2.1 Distribution by Resource File

| File | Timelines | Particles | AGD | Content focus |
| --- | ---: | ---: | ---: | --- |
| `__main.particle` | 23 | 54 | 0 | Shared templates for common water splashes, footsteps, UI/reel, alchemy and so on; also declares the load order of the other files |
| `magic_basic.particle` | 0 | 19 | 0 | Common base primitives for magic |
| `magic.particle` | 67 | 192 | 0 | Main magic effects: fireballs, crystals, black holes, bombs, rays and so on |
| `damage.particle` | 23 | 44 | 0 | Getting hit, knockdown, crush damage, lightning strikes and so on |
| `mana.particle` | 4 | 8 | 0 | Mana spawning, absorption and flight |
| `enemy.particle` | 260 | 252 | 16 | Regular enemy behavior, attacks, summons, deaths and many enemy-specific presentations |
| `enemyod.particle` | 126 | 118 | 11 | OverDrive/large enemy enhanced presentations |
| `enemy_attack_basic.particle` | 14 | 8 | 0 | Common timelines for enemy attacks/absorption |
| `enemyattr.particle` | 10 | 14 | 0 | Attribute attachments such as fire, ice and thunder |
| `attack.particle` | 35 | 66 | 2 | Player melee, shield, wheel, evade and hit effects |
| `attack_alice.particle` | 7 | 14 | 0 | Alice-specific presentations such as Shine Booster |
| `ui.particle` | 53 | 91 | 0 | Menus, status, hints, portraits and UI animation |
| `lp.particle` | 48 | 67 | 0 | Map LabelPoints, mechanisms, bonfires, doors, falling rocks and so on |
| `ser.particle` | 35 | 34 | 0 | Status effects |
| `puzzle.particle` | 40 | 72 | 0 | Puzzle switches, barriers, devices |
| `item.particle` | 14 | 39 | 0 | Item pickup, use, treasure chests and so on |
| `ep.particle` | 5 | 8 | 0 | Special states/presentations |
| `ev.particle` | 39 | 30 | 0 | Event and story presentations |
| `weather.particle` | 7 | 6 | 0 | Wind, weather and environment |
| `fatal.particle` | 3 | 39 | 0 | Dedicated to Fatal presentations |
| `mgm_dojo.particle` | 8 | 22 | 0 | Dojo minigame |
| `ui_mgm_farm.particle` | 7 | 9 | 0 | Farm minigame UI |
| `mgm_fish.particle` | 9 | 8 | 0 | Fishing minigame |
| `debug.particle` | 2 | 1 | 0 | Debug presentations |

## 3. Resource Loading and Initialization

The entry chain is:

```mermaid
flowchart LR
    A["EffectItemNel.initEffectItem"] --> B["Register 27 custom renderers"]
    B --> C["EfParticleManager.reloadParticleCsv"]
    C --> D["Resources.Load<TextAsset><br/>Basic/DataParticle/__main.particle"]
    D --> E["Recursively process @magic / @enemy / ..."]
    E --> F["EfParticleLoader<br/>particle templates"]
    E --> G["EfSetterP<br/>composite timelines"]
    E --> H["AttackGhostDrawer<br/>attack afterimages"]
    F --> I["On-demand initParticle / clone / merge"]
    G --> J["Interpreted by PTCThread"]
    I --> K["EffectItem + MeshDrawer"]
    J --> K
```

The fixed configuration of `EfParticleManager`:

- Resource folder: `Basic/DataParticle/`
- Main file: `__main`
- Extension: `.particle`
- `@name`: recursively load another `.particle`
- `%CLONE`: first copy a base template/timeline, then override this section's fields
- `%MERGE`: merge another section's content into the current section

The load order in `__main.particle` is fixed as `magic_basic → magic → damage → mana → enemy → enemyod → ... → debug`. For the same key the later definition overrides the earlier one, so the order itself is part of the behavior.

## 4. Three-Layer Core Model

### 4.1 `SETTER`: Composite Timeline

`/* ___ SETTER.key ___ */` defines a timeline that `PtcST("key")` can play. It is not a single particle but a lightweight script:

- Variables and expressions: `&cx`, `&cy`, `&agR`, random numbers, conditions, local assignment.
- Timing: `%WAIT`, `WAIT`, `%LOOP`, jumps and nested setters.
- Position: `%MYPOS`, `%TARGETPOS`, `%SIZE`, `%FOLLOW`.
- Presentation: a plain line is a particle key, `%EF` is a procedural `EffectItem`, `%AGD` is an attack afterimage.
- Feedback: `%SND`, `%PVIB`, `%QU_VIB/%QU_SINH/%QU_SINV` and others.
- Game objects can extend the DSL through `IEfPInteractale.readPtcScript`, so enemy/player-specific commands are not all in `PTCThread` itself.

The most common commands in the static catalog are `%CLONE` in 656 sections, `%SND` in 524, `%WAIT` in 327, `%MERGE` in 117, and screen shake/vibration commands in about 300. This shows that a single "effect" often orchestrates visuals, audio and camera feedback together.

The call path is:

`M2Attackable/MagicItem/Map2d.PtcST → PtcHolder (optional) → Effect.PtcST → PTCThreadRunner.makeST → PTCThread.run`.

Child effects created by `PTCThread` can prefix the key with `*`, in which case the child `EffectItem` is stocked by the thread; when stopping the thread you can choose to stop only the reader, or to stop the stocked child effects too.

### 4.2 `EfParticle`: Single Particle Template

`/* ___ key ___ */` defines a template. Key fields include:

- Emission: `count`, `maxt`, `delay`, loop time.
- Initial distribution: `xdf/ydf/zdf`, forward/reverse probability, index offset.
- Trajectory: `slen`, direction, travel distance, Bezier, gravity and bounce.
- Appearance: `zm`, `thick`, rotation, opacity, start/end colors and interpolation functions.
- Mesh transform: vertical scale, rotation, translation.
- Rendering: `type`, `layer`, gradation, material/blending.
- Optimization: camera bounds, quality scaling of particle count/speed.

There are 35 built-in `PtTYPE`s: dot, line, circle, bitmap, sequence image, star, diamond, arc, wire, electric arc, halo, blurred circle/polygon, shockwave, wind, door line and so on. The game registers another 27 renderers, such as `SMOKE(_L)`, `WATER_SPLASH`, `PARTICLE_SPLASH(_F)`, `LEAF`, `KISS`, `HEART`, `BUBBLE_*`, `FRAMERIPPLE`, `SHOCKWAVE_PIC`.

Templates do not end up creating lots of GameObjects. `EfParticle.FD_EfRun` iterates the logical particles every frame and writes vertices into the current `MeshDrawer`; `EffectMeshManager` groups and reuses Meshes by key, material and top/bottom. Usage counts of the main render types:

- `CIRCLE` 94, `BLURCIRCLE` 75, `SMOKE_L` 51, `HALO` 49.
- `POLYGON` 44, `LINE` 38, `DOORLINE` 31.
- 644 sections have no explicit `type` and mostly inherit it through `%CLONE/%MERGE`.

### 4.3 `AGD`: Attack Afterimage

`/* ___ AGD.key ___ */` is parsed by `AttackGhostDrawer` and used for blade flashes, punches, tentacles and large enemy attack trails. It differs from particles: the input is usually sample points/bone points before and after a motion, and the output is a continuous ribbon or segmented afterimage. The 24 resource files contain 29 AGDs in total, mostly in `enemy.particle`, `enemyod.particle` and `attack.particle`.

## 5. Runtime Containers, Coordinates and Lifecycle

### 5.1 Effect Containers

The main map initializes two `EffectNel`s:

- `EF`: limit 512, Dungeon effect camera, ordinary/bottom world effects, top Z=120, bottom Z=420.
- `EFT`: limit 80, final camera, final compositing/top-level effects, top Z=26, bottom Z=45.

Map chips use `EffectNelMapChip`, UI portraits use `EffectUIPicture`, and PostEffect itself is an `Effect<PostEffectItem>`. `Effect.setE/PtcN` returns `null` when the limit is reached, so the API must model "failed to play" as a normal result rather than assume success.

### 5.2 Coordinates

The input to world effects is map coordinates. `EffectNel.calcMeshXY` goes through `Map2d.map2u*` and the camera transform to get effect screen coordinates; without a map it converts at a `CLEN * 1/64` ratio. UI/final camera containers use a separate set of direct coordinates. The API therefore explicitly separates `EffectSpace` and `EffectTargetLayer` instead of taking a bare `Vector2`.

### 5.3 Delay and Start Age

How `EffectItem.clear` interprets `saf` is an easy trap:

- `saf >= 0`: actually runs only after that many frames of delay.
- `saf < 0`: starts immediately, but advances age by `-saf` frames in advance.

The API splits these into mutually exclusive `WithDelay` and `WithStartAge`, avoiding a hard-to-read "negative delay" convention.

### 5.4 Following and Holding

Follow modes are `CENTER/TOP/HIP/HEAD/SOURCE/DESTINATION/MAGICCIRCLE`. `PtcHolder` also manages hold slots: normal, action, confused state and `_NO_KILL`. When a character changes action, a state ends or an object is destroyed, timelines, stocked child effects and looping sounds can be killed in bulk by hold slot.

`PtcHolder` also passes the slow-motion factor to `PostEffect.addTimeFixedEffect`, keeping the time scale of the image, particles and actions consistent.

## 6. Other Presentation Systems

### 6.1 Procedural `EffectItem`

`EffectItem.initEffect` binds a static drawer by reflection on `fnRunDraw_{title}`; a delegate can also be passed directly through `setEffectWithSpecificFn`. `EffectItemNel` has 53 named drawers, including flash/iris, summons, explosion orbs, afterimage, shields, status UI and so on. There are also 41 literal `setEffectWithSpecificFn` call sites, used for object-private drawers such as boss nets, black holes, cut-ins, timers and target circles.

These effects often draw complex Meshes directly or access gameplay objects, and cannot be fully described by `.particle`.

### 6.2 Full-Screen `PostEffect`

`PostEffect` has 32 `POSTM` slots in three kinds:

- `PEMaterial`: full-screen materials for HP/MP reduction, flash, jamming, gas, worm trapped, stone, iris, whole ripple and so on.
- `PESpecial`: time scale, camera zoom/confuse, rain intensity, BGM low-pass/underwater, volume ducking, final image alpha.
- `PEInterrupt`: inserts bloom into the camera render pipeline.

It provides different envelopes such as basic, bounce, bounce2, absorbed and fade-in/out, and aggregates multiple sources by `MINMAX/ADD/SCREEN` rules. 113 explicit `setPE*` calls were found in the code; the most common are `ZOOM2`, `FINAL_ALPHA`, `SHOTGUN`, `GAS_APPLIED` and `JAMMING`.

### 6.3 Object-Level `TransEffecter`

`TransEffecter` registers a Transform, SpriteRenderer, MeshDrawer or custom interface, then stacks 38 kinds of `TEKIND` drawers:

- Position: random quake, horizontal/vertical sine shake, shift fadeout.
- Color: hit flash, added color, poison gas color, fade in/out, event darkening.
- Scale: bounce, absorption deformation, appear/disappear, squash, bubble deformation.

It groups and deduplicates by kind, and composes position, color and scale together at the end of a frame. It is neither a particle nor screen post-processing.

### 6.4 Persistent Map/Special Systems

- `M2DrawBinderContainer`: attaches long-lived draw delegates to map/camera updates, used for mechanisms, map chips and environment presentations.
- `EfParticleLooper/EfParticleOnce`: draw particles directly into the caller's Mesh; suited to bonfires, map mechanisms, previews and looping presentations that need no separate `EffectItem`.
- `M2WaterEffect/WaterEffectItem`: dedicated object pool for water surface hits, ripples, splashes and so on.
- `RainEffector`: caches collision lines within the camera range, maintains up to 24 raindrop hits, and draws rain lines separately.
- `DarkSpotEffect`: manages local dark areas by mover and spot, linked with PostEffect.
- `M2SinkEffect`: combined controller for underwater/sinking states, looping sounds and post-processing.
- `BonfireEffector/M2LpParticleDrawer`: draw persistent map particles through a looper and a draw binder.
- `M2DropObjectReader`: drop effects with simplified physics such as blood, eggs and liquids use a separate draw callback.
- PixelLiner/Spine sequences are the image/animation source for many custom renderers, but do not handle emission or lifecycle.

## 7. Abstract API

The concrete implementation plan was a separate document that is not in this repository; the implemented API is documented in [doc/Particles/README.md](../../Particles/README.md). `.ceffect` uses the vanilla `.particle` content format directly and is fed into the native `EfParticleManager` loading flow by the compatibility layer, without a separate Definition or particle format.

The public contract of the new plan is unified as:

- `ParticlesAPI.Effects`: the single static entry point, returning `EffectAPI`.
- `EffectFileAPI`: registers embedded `.ceffect` files and builds a virtual file directory.
- `EffectPlayRequest`: a timeline's anchor, space, layer, follow, parameters and owner.
- `ParticleSpawnRequest`: a single particle's coordinates, layer, lifetime, delay and start age.
- `EffectRuntime`: wraps this play's vanilla `PTCThread` or `EffectItem`.
- `EffectScope`: the set of Runtimes owned by one cast or phase, cleaned up together when the phase exits.
- Compatibility layer: injects into the vanilla loading flow and isolates ver029 types.

Example:

~~~csharp
using EffectScope fx = ParticlesAPI.Effects.BeginScope(owner: Context.Self);

EffectRuntime charge = fx.PlayTimeline(
    "mymod_fireball_prepare",
    EffectPlayRequest.At(Context.Self.Position)
        .Follow(Context.Caster, EffectFollowPoint.MagicCircle)
        .Set("angle", angle)
        .Set("facing", facingRight ? 1 : -1)
        .Set("color", 0xFF66CCFF));

charge.Stop(EffectStopMode.IncludeSpawnedEffects);
~~~

### 7.1 Native Backend Mapping

The backend should live in the compatibility layer that is allowed to reference the game assemblies (CradleLoader/CLBasic), not back in the author layer:

| API kind | ver029 mapping | backend token |
| --- | --- | --- |
| `.ceffect` loading | Virtual `getParticleScript` + `reloadParticleCsv` | `OPtc/OPtcSetter/OAgd` |
| `PlayTimeline` | `IEffectSetter.PtcST(key, listener, follow, VariableP)` | `PTCThread` |
| `SpawnParticle` | `IEffectSetter.PtcN(key, x, y, z, time, saf)` | `EffectItem` |
| Procedural extension | `IEffectSetter.setE(key, x, y, z, time, saf)`, must be allowlisted | `EffectItem` |
| Post-processing extension | `PostEffect.setPE/setPEbounce/...` + `POSTM` | `PostEffectItem` |

Key backend rules:

1. Timeline parameters should create a `VariableP` dedicated to this request and pass it to `PtcST`, not go through the static `PTCThreadRunner.PreVar`.
2. `TimelineOnly` maps to `PTCThread.kill(true)`; `IncludeSpawnedEffects` maps to `kill(false)`.
3. If a dynamic anchor resolves to a native `IEfPInteractale`, use native bone following; otherwise only the center coordinate can be sampled, and support for head/hip/magic-circle must not be claimed.
4. `EffectTargetLayer.WorldTop` selects `Map2d.getEffectTop()`; the ordinary world layer selects `Map2d.getEffect()`.
5. Queries must distinguish setter, particle, AGD, programmatic drawer and POSTM, and must not mix them in one string dictionary.
6. `TryPlay` should treat a full container, an unloaded map, a missing key and an invalid anchor as recoverable failures.

## 8. Known Risks and Anomalies

1. `PTCThreadRunner.PreP` is a static variable container and is not cleared consistently after a thread is created. Vanilla code usually relies on the next call overwriting the same-named variables, but if a third party omits a parameter it may inherit the previous value. The new API isolates this with a per-request `VariableP`.
2. `EfParticle` uses many static scratch fields (`Md/cx/cy/tz/ran/...`), so it can only draw on the game's main thread, non-reentrantly.
3. There are 5 duplicate keys: `cp_alchemy_pot_light`, `fatal_breathe`, `ui_absorb_darken`, `mimic_ironball_init_grawl`, `webshot_appear`. On first load the later definition overrides the earlier one; this may be an intentional override or a leftover asset.
4. `hit_en_itembomb_mag_halo` in `magic.particle` writes `type TOP_ADD`; `TOP_ADD` is actually an `EFLAY`, not a `PtTYPE`. Because the section clones an existing template, the renderer keeps the inherited value, but the top layer is not set correctly; this looks like an asset typo.
5. When `PostEffect` constructs `AMtr[POSTM.SEPIA]`, the internal type it passes is `POSTM.STONEOVER`. The array slot still works, but the internal identifier/diagnostics may be wrong; this should be checked at runtime when upgrading the compatibility layer.
6. Programmatic drawers depend on the reflected name `fnRunDraw_{key}`. Obfuscation, renaming or new parameters in a later version all make the effect impossible to find at runtime; the backend should pre-check the allowlist at startup.
7. Both the main `EF` and the top-level `EFT` have hard limits, and particle counts are also trimmed by the `X.EF_LEVEL_NORMAL/UI` quality settings. Visual checks should not assume a fixed particle count.

## 9. Verification and Next Steps

What is done so far is full static coverage of the resources, the API contract design and the method for landing the native backend; the repository does not contain a C# implementation of the API. After implementing the backend yourself and hooking it into the native assembly, the following dynamic checks should still be done in the actual game:

1. After startup, enumerate the three dictionaries of `EfParticleManager` and compare them with the CSV catalog.
2. Play at least one representative effect for each renderer type and check the three coordinate systems: world, top level and UI.
3. Check dynamic follow for center/head/hip/magic-circle.
4. Check that stopping a scope also stops stocked particles and looping sounds.
5. Check PostEffect aggregation, suppression and cleanup on map change.
6. Run the same catalog script against the assemblies/resources after a ver029 upgrade, and use key differences and method signature differences as the compatibility gate.
