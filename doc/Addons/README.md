# Custom items, plugins and skills (Addons)

Mods can add items, plugins (the game's enhancers, Enhancer) and skills to the game. Write the three kinds of definition files `.citem`, `.cplugin`, `.cskill` in CradleToolkit, and registration code is generated on save; gameplay goes in files next to them such as `X.citem.cs`. At startup CradleLoader scans mod assemblies for definitions and puts them into the vanilla item table, plugin table and skill table.

## Definition files

In CradleToolkit: Add → New Item → CradleLoader → Item / Plugin / Skill. Double-clicking opens a form editor, with a preview of how it looks in game at the top and validation results under each field. On creation the id is filled in automatically as "project name.file name".

A file is a single XML element with version `Version="1"`. The file name is the generated C# class name (`Potion.citem` → `Potion`, and `Potion.Id` is its id), so the file name must be a valid class name.

### Common fields

- **Id**: lowercase letters and digits, segments separated by `.`, `_`, `/`, `-`, at least two segments, e.g. `mymod.potion`. Saves record by id, so do not change it after release.
- **Name and description** (`NameKey`/`TitleKey`, `DescriptionKey`): plain text, or `&&key`. `&&key` looks in the game's text table first, then in CradleLoader's string table (including mod `.clang`); anything else is shown as is. When the name is empty, the id is shown.
- **Icon**:
  - Items and skills take a vanilla item icon number (index into `MTR.AItemIcon`); plugins take the frame name of a vanilla plugin icon;
  - Or the id of an image in the mod's Res: an `MImage` field marked `[CLResource]` in the project, written as `ClassName.FieldName` (same as shown in the CUI Image dropdown), or as the full name with namespace. Entries read as Image in a `.cres` are such fields.
  - When empty, items pick one by category; plugins use frame 0; skill books default to icon 18.

Images from Res are drawn into the vanilla icon atlas when the game starts; those larger than vanilla icons are scaled down proportionally (point sampling). Skills also use it to draw the large image in the skill menu (scaled up by an integer factor to about half the size of the vanilla large image); for skills without a Res image, the large image uses the skill book icon.

### .citem

```xml
<CItem Version="1" Id="mymod.glowberry" NameKey="Glow Berry" DescriptionKey="&&mymod_glowberry_desc"
       Icon="Icons.GlowBerry" Color="" Price="30" StackLimit="10" Category="FRUIT" OnUse="true" />
```

| Attribute | Meaning |
| --- | --- |
| `Kind` | Item kind: `Item` (default), `Staff` (magic staff), `Grenade`, `Chest` or `Food`; see below |
| `Price` | Price, ≥ 0 |
| `StackLimit` | Maximum stack per slot, ≥ 1 |
| `Category` | Flag names of vanilla `NelItem.CATEG`, joined with `\|`, e.g. `TOOL\|FRUIT`; `OTHER` or empty means no category. Vanilla ignores misspelled names. Affects inventory grouping and the default icon when Icon is empty. The following flags need not be filled in by hand and are removed if written: `CURE_HP`, `CURE_MP`, `CURE_EP`, `CURE_MP_CRACK`, `SER_APPLY`, `SER_CURE` (set by `Use` effects), `BOMB` (set for `Kind="Grenade"`), `BOTTLE`, `FOOD` (set for `Kind="Food"`) |
| `Color` | Icon color, `#RRGGBB` or `#AARRGGBB`. Vanilla item icons are single-color silhouettes; when empty, the vanilla color for the icon number is used; Res images are shown in their original colors when empty |
| `OnUse` | Whether there is a use callback, see below; grenades use `OnExplode`, see the Grenades section; food uses `OnEat`, see the Food section |

`Use` and `Cooking` are optional child elements that only take effect when present. The effects use vanilla item table values and statuses directly, with no code needed from the author:

```xml
<CItem Version="1" Id="mymod.milk" NameKey="Milk" Price="20" StackLimit="10" Category="">
  <Use HP="18" MP="3" EP="25" GradeMultiplier="3.9" />
</CItem>
```

Attributes of `Use`; all values are integers and can be negative:

| Attribute | Meaning |
| --- | --- |
| `HP` | Restores HP; negative reduces HP |
| `MPCrack` | Repairs cracks in the MP gauge |
| `MP` | Restores MP; negative consumes MP |
| `EP` | Raises EP; negative lowers EP |
| `Cure` | Statuses removed, joined with `\|`; status names below |
| `Apply` | Statuses applied, same format as `Cure` |
| `ApplyLevel` | Strength of applied statuses, default 1; only effective when `Apply` is set |
| `GradeMultiplier` | Multiplier at the highest grade (grade 4), ≥ 0, default 3. Each value is ×1 at grade 0 and increases linearly with grade up to this multiplier |

Status names for `Cure` and `Apply`: `CONFUSE` (Confusion), `POISON` (Poison), `PARALYSIS` (Paralysis), `BURNED` (Burning), `SHIELD_BREAK` (Shield Break), `SLEEP` (Sleep), `JAMMING` (Empty-headed), `FROZEN` (Frozen), `DRUNK` (Woozy), `STONE` (Stiff), `WEB_TRAPPED` (Sticky), `ATK_UP` (Attack up), `DEF_UP` (Defense up), `ATK_DOWN` (Attack down), `DEF_DOWN` (Defense down), `SEXERCISE` (Aroused).

Attributes of `Cooking`:

| Attribute | Meaning |
| --- | --- |
| `Type` | Ingredient type; empty means not an ingredient. One of `WHEAT` (Grains), `VEGI` (Vegetable), `MEAT` (Meat), `FISH` (Seafood), `FRUIT` (Fruit), `MUSH` (Mushroom), `EGG` (Egg), `WATER` (Water), `FLOWER` (Flower), `SEASONING` (Seasoning), `HERB` (Herb), `OTHER` (Other), `CRAFTMATERIAL` (Crafting), `JEWEL` (Minerals), `ENEMY` (Monster drop), `CUSHION` (Cushioning), `BEAN` (Bean), `MILK` (Milk) |
| `Fullness` | Fullness given by dishes made with it, ≥ 0, default 1 |
| `Effects` | Effects carried by dishes made with it, format `EFFECT:power`, joined with `\|`, e.g. `MAXHP:45\|ATK_MAGIC:40`. power is an integer 0–1000 |

Effect names for `Effects`: `MAXHP`, `MAXMP`, `MANA_NEUTRAL`, `SHIELD_ENPOWER`, `ATK`, `ATK_MAGIC`, `ATK_MAGIC_OVERSPELL`, `PUNCH_DRAIN`, `EVADE_NODAM_EXTEND`, `ARREST_HPDAMAGE_REDUCE`, `ARREST_MPDAMAGE_REDUCE`, `SMOKE_RESIST`, `ARREST_ESCAPE`, `FIRE_DAMAGE_REDUCE`, `ELEC_DAMAGE_REDUCE`, `SER_FAST`, `SINK_REDUCE`, `CHANT_SPEED_OVERHOLD`, `REEL_SPEED`, `SER_RESIST`, `LOST_MP_WHEN_CHANTING`, `CHANT_SPEED`, `MP_GAZE_RESIST`, `FROZEN_DAMAGE_REDUCE`, `SLEEP_RESIST`, `ITEMDROP_RATIO`.

Items with `Use` can be used without `OnUse`; with `OnUse` on, the callback runs after the game's effects. With `Cooking`, vanilla cooking recipes can use the item as an ingredient, and the dishes made carry the `Effects`.

#### Staffs

Items with `Kind="Staff"` are magic staffs; they go into the vanilla staff table and can be equipped like the staffs in the game. Staffs do not use `Category`, `Use`, `Cooking` or `OnUse` (staffs can only be equipped, not used).

```xml
<CItem Version="1" Id="mymod.ember_staff" Kind="Staff" NameKey="Ember Staff" Price="200" StackLimit="1" Category="" OnUse="false">
  <Staff Color="#FF8A3D" HeadX="10" HeadY="0" GlowPath="M0,-11 L11,0 L0,11 L-11,0 Z" Look="" NearPower="1 1.8" CastSpeed="1 1.1" />
</CItem>
```

Attributes of `<Staff>`:

| Attribute | Meaning |
| --- | --- |
| `Color` | Color of the staff head glow when fully charged, `#RRGGBB` or `#AARRGGBB`, default `#BAF4FF` (vanilla's pale cyan). With the default color and no `GlowPath`, the glow is the same as vanilla. The trail when swinging the staff to cast uses this color too (same as the default staff with the default color) |
| `HeadX` | Where the glow and magic come out, along the staff, in pixels, + toward the tip, default 0 |
| `HeadY` | Where the glow and magic come out, perpendicular to the staff, in pixels; with the staff lying flat and the head on the left, + is toward the bottom of the image, default 0 |
| `GlowPath` | Shape of the glow, replacing the round glow orb, see below; empty is the vanilla round glow |
| `Look` | Res image id of the staff picture, size and format below; empty is the default staff's look |

The `Look` image is a 411×188 template: 3 columns × 4 rows, each cell 137×47, each cell holding one layer of the staff. The default staff has 11 layers (m and b2 each have a `_dark` shading layer), placed into the cells in AAImg order, with one cell left unused. The default staff is drawn in the middle of each cell; the extra space in a cell can hold a larger staff head. The template's reference image marks which layer each cell is. CradleToolkit's staff editor has Download template and Upload picture buttons. When the size is wrong, the default look is used and a warning is logged.

Numeric attributes take one or two numbers: two numbers are the values at grade 0 and grade 4; one number means the same value at every grade. When `<Staff>` is omitted, values use the defaults in the table below; when `<Staff>` is present, numeric attributes not written are ×1.

| Attribute | Name in game | Default | Advanced |
| --- | --- | --- | --- |
| `NearPower` | Short-range | `1 1.4` | |
| `FarPower` | Long-range | `1 1.6` | |
| `NearReach` | Reach | `1` | |
| `NearPunchSpeed` | Swing speed | ×1 | |
| `CastSpeed` | Cast speed | `1 1.24` | |
| `LockonPower` | Lock on | `1 1.4` | |
| `Stability` | Retention | `1 1.52` | |
| `MpUseRatio` | Efficiency | `1 1.2` | |
| `Neutral` | Balance | `1 1.2` | |
| `NearShotgunPower` | Shotgun power | `1 1.4` | Yes |
| `ManaSplashRatio` | Mana scatter | ×1 | Yes |
| `DrainAfterLock` | Mana absorb lock | `1 1.5` | Yes |
| `CastSpeedOverhold` | Cast speed when MP is depleted | ×1 | Yes |
| `MagicPrepareSpeed` | Spell wind-up speed | ×1 | Yes |

`GlowPath` is the shape of the glow when fully charged, replacing the vanilla round glow orb. The path is SVG-style, with coordinates in pixels relative to the staff head (0,0), y downward. Commands are `M m L l H h V v C c Q q Z z` (lowercase is relative), numbers separated by commas or spaces, and it must start with `M` or `m`. Each subpath is filled as a fan from 0,0, so the shape must enclose 0,0. The vanilla glow orb has a radius of about 11 pixels. The shape does not rotate with the staff, and the arc sparks around it appear as usual. `M0,-11 L11,0 L0,11 L-11,0 Z` is a diamond with an 11-pixel radius.

#### Grenades

Items with `Kind="Grenade"` are grenades, thrown like vanilla grenades. They do not use `Category`, `Use`, `Cooking` or `OnUse`.

```xml
<CItem Version="1" Id="mymod.frost_bomb" Kind="Grenade" NameKey="Frost Bomb" Price="80" StackLimit="10" OnExplode="true">
  <Grenade Type="Stun" Damage="40 90" MpDamage="0" Radius="5" Color="#7FD8FF" />
</CItem>
```

Attributes of `<Grenade>`:

| Attribute | Meaning |
| --- | --- |
| `Type` | One of the three vanilla grenades, see the table below, default `Fire` |
| `Damage` | HP damage, written like the staff's numeric attributes; when omitted, the type's default is used |
| `MpDamage` | MP damage, written like `Damage` |
| `Radius` | Explosion radius in tiles, must be greater than 0, written like `Damage` |
| `Color` | Color of the aiming arc and explosion ring, `#RRGGBB` or `#AARRGGBB`; empty is the in-game color |

| `Type` | Name in game | `Damage` | `MpDamage` | `Radius` |
| --- | --- | --- | --- | --- |
| `Fire` | Grenade | `220 350` | `0` | `2.9 3.3` |
| `Stun` | Stun Grenade | `55 130` | `0` | `6.5 7.2` |
| `Magic` | Magic Grenade | `7 15` | `6 17` | `4.5 5.8` |

`Damage`, `MpDamage` and `Radius` take one or two numbers: two numbers are the values at grade 0 and grade 4; one number means the same value at every grade.

`OnExplode="true"` turns on the explosion callback; the code goes in `.citem.cs` and is called once each time a grenade explodes:

```csharp
using CradleLoader.Addons.Runtime;

namespace MyMod
{
    public sealed partial class FrostBomb
    {
        private void OnExplode(IGrenadeExplosion explosion)
        {
            // explosion.ItemId, explosion.Grade (grade 0–4), explosion.X, explosion.Y (map coordinates), explosion.Radius (tiles)
        }
    }
}
```

#### Chests

Items with `Kind="Chest"` are chests, opened from the item menu like vanilla chests. Each time one is opened, one row is picked at random from `Prizes` and that prize is given. They do not use `Icon`, `StackLimit`, `Use` or `Cooking`, and need no code.

```xml
<CItem Version="1" Id="mymod.lucky_box" Kind="Chest" NameKey="Lucky Box" Price="50">
  <Chest Rare="true" Color="#C8A060" Prizes="fruit_apple0:2:0:3|mymod.berry:1:2:1" />
</CItem>
```

Attributes of `<Chest>`:

| Attribute | Meaning |
| --- | --- |
| `Rare` | Whether it is a sparkling chest, default `false` |
| `Color` | Color of the chest, `#RRGGBB` or `#AARRGGBB`, default `#C8A060` |
| `Prizes` | Prize table, at least one row |

`Prizes` is written as `item:count:grade:weight`, rows joined with `|`; trailing parts can be omitted:

- `item`: a game item key (e.g. `fruit_apple0`), or the id of an Addons item (e.g. `mymod.berry`). Only letters, digits, `_`, `.`, `-`.
- `count`: count, 1–99, default 1.
- `grade`: grade, 0–4, default 0.
- `weight`: weight, 1–99, default 1. The weight is how many times the row is repeated in the prize table: a row with weight 3 is three times as likely to be drawn as a row with weight 1.

#### Food

Items with `Kind="Food"` are food. When eaten or drunk, the effects go through the vanilla stomach resolution, like vanilla dishes. They do not use `Category`, `Use` or `Cooking`; the callback is `OnEat`.

```xml
<CItem Version="1" Id="mymod.ember_stew" Kind="Food" NameKey="Ember Stew" Price="60" StackLimit="5" OnEat="true">
  <Food Fullness="6" Effects="MAXHP:20|ATK:30" Drink="false" EdibleInBattle="true" Rots="true" DigestRate="1" />
</CItem>
```

Attributes of `<Food>`:

| Attribute | Meaning |
| --- | --- |
| `Fullness` | Amount added to the stomach when eaten, 1–28 (a full stomach is 28), default 4 |
| `Effects` | Effects of this food, format `NAME:level`, joined with `\|`. level is an integer from -100 to 100, the final effect level of the dish. No effects by default |
| `Drink` | Whether it is a drink: drunk rather than eaten. Requires an empty bottle in the inventory, like vanilla drinks. Default `false` |
| `EdibleInBattle` | Whether it can be eaten during battle, default `false`; drinks can always be drunk |
| `Rots` | Whether it spoils: goes bad after battles outside safe areas, except when kept in a lunch box. Default `false` |
| `DigestRate` | Multiplier of digestion speed, greater than 0, default 1 |

Effect names for `Effects` are the same as `Effects` of `Cooking` above, plus `EGG_RESIST` (Egg resistance). Grade does not change food effects.

`OnEat="true"` turns on the eat callback; the code goes in `.citem.cs` and is called once when eaten or drunk:

```csharp
using CradleLoader.Addons.Runtime;

namespace MyMod
{
    public sealed partial class EmberStew
    {
        private void OnEat(IFoodEaten food)
        {
            // food.ItemId, food.Amount (fraction of this serving that went into the stomach, 0–1; only part is eaten when the stomach is nearly full), food.Drink
        }
    }
}
```

### .cplugin

```xml
<CPlugin Version="1" Id="mymod.feather" ItemId="mymod.glowberry" TitleKey="Feather Charm"
         DescriptionKey="" Icon="Icons.Feather" Cost="1" OnEquip="true" />
```

| Attribute | Meaning |
| --- | --- |
| `ItemId` | Id of the owning item, which must be an Addons item (a `.citem` of this mod or another mod), not a vanilla item. The editor picks from `.citem` files in the project; ids from other mods are typed by hand |
| `Cost` | Number of plugin slots taken when equipped, ≥ 0 |
| `OnEquip` | Whether there is an equip callback |

### .cskill

```xml
<CSkill Version="1" Id="mymod.nightsight" ItemId="mymod.glowberry" TitleKey="Night Sight" DescriptionKey=""
        Icon="Icons.NightBook" Unlock="ConsumeOwnerItem" Tab="Magic" TriggerKey="Ctrl+G" OnEnable="true" />
```

| Attribute | Meaning |
| --- | --- |
| `ItemId` | Id of the owning item, same as for plugins |
| `Unlock` | When it is learned: `OwnItem` when the item is obtained; `ConsumeOwnerItem` when the item is used successfully (default); `External` only when code calls `CLAddonsAPI.SetSkillObtained` |
| `Tab` | Which page of the skill menu lists it: `Attack` (default), `Magic`, `Defense`, `HP`, `MP`. The player toggles the skill there with Use |
| `TriggerKey` | Trigger keys; empty means a passive skill. Join several keys with `+`, e.g. `z+x`, `ba+z`, `Ctrl+G`. Format and recording below |
| `OnEnable` | Whether there is an enable callback |

How to write `TriggerKey`:

- In the editor, click the **Trigger keys** box, hold down the keys to use, and release them all to finish recording. Esc cancels; the × next to the box clears the trigger keys, turning the skill back into a passive skill.
- When recording, if all pressed keys are among `Z X C A S D`, left Shift and the arrow keys of the game's default layout, they are recorded as game keys (`z x c a s d lsh ta ba la ra`), which follow the player's key settings and work on gamepads too. With Ctrl, Alt or other keys, the whole set is recorded as keyboard keys, e.g. `Ctrl+G`, `E+Q`, `Shift+F5`.
- When writing by hand, **game keys** are lowercase: `z x c a s d lsh` (`lsh` is the evade key, left Shift by default), and directions are `ta ba la ra` (up, down, left, right). They follow the player's key settings and work on gamepads too.
- **Keyboard keys** use Input System key names, and several can be written: letters `A`–`Z`, `Digit0`–`Digit9`, `F1`–`F12`, `Numpad0`–`Numpad9`, `NumpadPlus`, `NumpadMinus`, `NumpadMultiply`, `NumpadDivide`, `NumpadPeriod`, `NumpadEnter`, `Space`, `Enter`, `Tab`, `Backspace`, `Insert`, `Delete`, `Home`, `End`, `PageUp`, `PageDown`, arrow keys `UpArrow`, `DownArrow`, `LeftArrow`, `RightArrow`, symbol keys `Backquote`, `Minus`, `Equals`, `LeftBracket`, `RightBracket`, `Backslash`, `Semicolon`, `Quote`, `Comma`, `Period`, `Slash`.
- `Ctrl`, `Shift` and `Alt` must be written together with at least one keyboard key, e.g. `Ctrl+G`, `Ctrl+Shift+F5`. The modifiers pressed must match exactly what is written; pressing more or fewer does not trigger. Order does not matter; the canonical order is game keys, Ctrl, Shift, Alt, keyboard keys.
- The two kinds can be mixed, e.g. `ba+Ctrl+G`. Case matters: `a` is game key A, `A` is the keyboard A key.
- Fires once at the moment all keys in the combination are held; holding them does not fire repeatedly. When game keys trigger, the game's own actions still run as usual.
- Under the trigger keys, the editor lists what else this key combination does in game (default layout); for example `z+x` warns that it overlaps vanilla Burst (hold X+Z), attack and magic.
- The controls help bar of the skill menu shows game keys with the game's key icons and keyboard keys as text: `z+x` is shown as key icons, `Ctrl+G` as `Ctrl+G`.

Plugins and skills with no owning item selected only generate the `Id` constant, are not registered, and get a warning in the error list. At runtime, plugins and skills whose owning item cannot be found, definitions with duplicate ids, and malformed definitions are logged as errors and skipped, without affecting other definitions.

### Renaming and file names

- When a definition file is renamed, CradleToolkit also renames the `X.citem.cs` next to it (likewise `.cplugin.cs`, `.cskill.cs`) and the class name inside.
- Two definition files with the same name in the same folder (e.g. `Charm.citem` and `Charm.cplugin`) are an error, since the two files generate classes with the same name.
- A file name cannot be a C# keyword or a member name (e.g. `Id`, `OnUse`); otherwise it is an error.
- A missing callback file or callback method, or a callback file whose namespace differs from the definition file, is reported in CradleToolkit's error list.

## Callbacks

Click **Add OnUse** in the editor (OnEquip for plugins, OnEnable for skills): it turns the switch on in the definition file, creates `Potion.citem.cs` next to the definition file (nested under it), adds an empty method and jumps to it. The button then becomes **Go to OnUse**; the × next to it only turns the switch off and keeps the code. Skills with trigger keys also have **Go to OnTrigger**.

```csharp
using CradleLoader.Addons.Runtime;

namespace MyMod
{
    public sealed partial class GlowBerry
    {
        private ItemUseResult OnUse(IItemUseContext context)
        {
            // context.ItemId, context.Grade (grade 0–4)
            return ItemUseResult.Succeeded;
        }
    }

    public sealed partial class FeatherCharm
    {
        private readonly IAddonStateStore state;

        // To get services, write a constructor; Addons injects them.
        public FeatherCharm(IAddonStateStore state) => this.state = state;

        private void OnEquip(IPluginContext context, IBehaviorLifetime lifetime)
        {
            lifetime.Track(StartGlowing());   // Disposed on unequip or save change
        }
    }

    public sealed partial class NightSight
    {
        private void OnEnable(ISkillContext context, IBehaviorLifetime lifetime) { }

        private void OnTrigger(ISkillContext context) { }
    }
}
```

| Callback | When it is called |
| --- | --- |
| `OnUse` | Runs synchronously when the player actually uses the item. When the game opens the item menu it only probes whether the item can be used and does not run `OnUse`. Returning `Succeeded` makes vanilla treat it as used up (returns 1) and unlocks `ConsumeOwnerItem` skills; for `Rejected` and `Failed` vanilla returns 0. When the item also has `Use` effects, the vanilla effects decide whether this use consumed it: `OnUse` runs only after the vanilla effects take effect, and its return value no longer affects this use; when the vanilla effects do not take effect, `OnUse` is not run. Items with neither `OnUse` nor `Use` effects cannot be used, so `ConsumeOwnerItem` skills require the item to be usable and used successfully (`OnUse` returns `Succeeded`, or it has `Use` effects) |
| `OnEquip` | When the plugin is equipped, and after loading a save or starting a new game while the plugin is still equipped. The lifetime is released on unequip or save change |
| `OnEnable` | When the skill is on (learned and Use checked), and after loading a save or starting a new game. The lifetime is released when it is turned off, forgotten, or on save change |
| `OnTrigger` | At the moment the skill is on and all trigger keys are held. The player must be able to control the character: a save is loaded, no menu or UI is open, not in a cutscene; typing in the console does not count |

- The class holding the callbacks is created each time the game is entered (loading a save or a new game), and the instance ends on returning to the title screen; the class can have one public constructor whose parameters come from services: `IAddonStateStore`, `IModifierSink`, and services registered by `IAddonModule`; unregistered concrete classes are constructed on the spot. If it cannot be constructed, an error is logged during startup and the definition is skipped.
- When the lifetime is released, only objects passed to `Track` are disposed; the class holding the callbacks is not disposed itself.
- Exceptions thrown by callbacks go to the error log and only affect that one call; after a plugin or skill fails to turn on, it is not retried until it is unequipped or the save changes.
- The generated `X.citem.g.cs` is overwritten by the generator on save; do not edit it. Definition files need not ship with the package; the generated code is compiled into the dll.

## Behavior in game

- **Items**: go into the vanilla item table with key `cl_item_<transliterated id>_<hash>`. In the inventory they display, stack and sell like vanilla items.
- **Plugins**: the player gets a plugin on obtaining its owning item (pickup, rewards and other paths through `NelItemManager.getItem`); it appears on the vanilla plugin page, and equipping is limited by the number of slots; it cannot be equipped when slots run out.
- **Skills**: after being learned according to `Unlock`, they appear on the `Tab` page of the skill menu and are on by default. Each skill also has a skill book item, and using it also teaches the skill.
- **Saves**: obtained and on/off states of plugins and skills are stored in CradleLoader's mod save data (`cl.addons/state`) and rebuilt from the new save on save change.

## Code API

`CradleLoader.Addons.CLAddonsAPI`:

| Member | Purpose |
| --- | --- |
| `IsReady`, `IsGameAdapterInstalled` | Whether the definition scan has finished; whether they have been installed into the vanilla item table |
| `Catalog` | All definitions (including a read-only mirror of vanilla content): `GetItem`, `GetPlugin`, `GetSkill`, etc. |
| `SetPluginObtained(id, bool)`, `SetPluginEnabled(id, bool)` | Give or take away a plugin, equip or unequip it. Requires being in game; without a game, returns false and does nothing; also returns false when it cannot be equipped (not obtained, not enough slots) |
| `SetSkillObtained(id, bool)`, `SetSkillEnabled(id, bool)` | Learn or forget a skill, turn it on or off. Requires being in game; without a game, returns false and does nothing |
| `TriggerSkill(id)` | Triggers the skill as if the trigger keys were pressed (regardless of whether the player can currently act); returns false when the skill is off or cannot trigger |
| `EquipStaff(id, grade = 0)` | Puts the staff in the player's hands, grade 0 to 4, without going through the inventory. Requires being in game; returns false when the id is not a staff or the grade is invalid |
| `State` | `IAddonStateStore`: queries obtained and on/off states of plugins and skills (`IsObtained`, `IsEnabled`). A mod's own data uses `CLAPI.Save` (`[CLSaveData]`) and is saved with the save |
| `Modifiers` | `IModifierSink`: registers value modifiers by source and evaluates them. It is only a registry shared by mods; CradleLoader does not hook it into vanilla values |

Without CradleToolkit you can register by hand: mark a class with `[ItemDefinitionProvider]` (`[PluginDefinitionProvider]`, `[SkillDefinitionProvider]`), write a static method `BuildDefinition()`, and build and return the definition with `ItemDefinitionBuilder` etc. The generated `X.citem.g.cs` is written this way; use it as a reference.

`[ItemOverlayProvider]` + `ItemOverlayBuilder` attach before/after behavior to existing items (vanilla or from other mods): `IItemOverlayBehavior.BeforeUse` / `AfterUse` run before and after the original behavior, ordered by `Priority` and id, and cannot block or replace the original behavior.

`[AddonModule]` goes on a class implementing `IAddonModule`; in `Configure(AddonServiceCollection)`, register services with `AddSingleton` and `AddTransient` to be injected into the classes holding callbacks.

## Testing

After enabling the mod console in settings, commands such as `give`, `use`, `addons`, `plugin` and `skill` can directly give items, equip plugins, learn skills and trigger skills. See [Mod console](../DevConsole/README.md).
