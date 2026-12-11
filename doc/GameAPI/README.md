# Game API

`CLAPI.Game` is the entry point for mods to reach the game itself. Mods get the vanilla objects directly (`PR`, `NelEnemy`, `M2Attackable`, `Map2d`, `ItemStorage`,
`NelItem`, `UiGameMenu`, `EvReader`, `ENHA.Enhancer`, `PrSkill`, `StoreManager`, ...); anything vanilla does in one line, call vanilla directly.
CradleLoader provides only two things:

- "Something happened" events that vanilla does not have: all of them are static events on `CLAPI.Game.Callbacks`, with vanilla objects as payload fields;
- A few static operations that are tedious or full of pitfalls in vanilla (finding root objects, changing maps, weather, enabling plugins, enabling skills, multiple currencies, BGM, ...).

See [GameAPI-Spec.csv](GameAPI-Spec.csv) for per-member signatures and contracts.

```csharp
PR player = CLAPI.Game.World.CurrentPlayer;
if (player != null && player.isNormalState())
{
    player.cureHp(50);
}

NelItem item = CLAPI.Game.Items.Find(itemKey);
if (item != null)
{
    CLAPI.Game.Inventory.Main?.Add(item, 3, 0);
}

CLAPI.Game.Callbacks.MapChanged += (_, e) =>
{
    if (e.Current != null)
    {
        Logger.LogInfo($"Entered {e.Current.key}");
    }
};

// Events that vanilla raises on instances are static too; filter by the object yourself.
CLAPI.Game.Callbacks.PlayerDied += (_, e) => Logger.LogInfo("Player went down");
CLAPI.Game.Callbacks.HpDamageApplied += (_, e) =>
{
    if (e.Target is NelEnemy enemy)
    {
        Logger.LogInfo($"{enemy.key} lost {e.Amount}");
    }
};
```

## Static entry points

| Group | Contents |
| --- | --- |
| `Input` | Query keys by game action (follows rebinding), direction |
| `Assets` | Whether assets are ready (`IsReady`), run once ready (`WhenReady`) |
| `Localization` | Current language |
| `World` | Current player and map, map change, temporary worlds, weather, day/night, danger level, dark area toggle |
| `Battles` | Open a battle point with the game's opening effect, stage a point so its fight spawns nothing and never ends by itself, let a won fight end without the game's victory, end the running fight by code |
| `Items` | Get item definitions by key |
| `Inventory` | Main inventory (for other containers use vanilla `IMNG` directly) |
| `Menu` | Whether the game menu is open, current menu, request opening, add custom categories |
| `Events` | Start events, switch events |
| `Quests` | Quest tracker, get quests by key, progress, remove |
| `Economy` | Balances of multiple currencies, add money, spend money |
| `Audio`, `Audio.Bgm` | Play sound effects; background music |
| `Enhancers` | Get plugins by key, slots, obtain/remove/enable |
| `Skills` | Get skills by key, obtain/remove/enable/control type |
| `Progress` | Story progress, named flags, named counters, story flags |
| `Save` | Request a vanilla autosave (mods' own save data goes through `CLAPI.Save`) |
| `Stores` | Get stores by key |
| `Callbacks` | Static game events |

## Rules

- **Return `false` / `null` when it cannot be done**: when the world is not built yet (title screen, loading a save) or vanilla refuses, operations return `false` or `null`, and queries return empty or zero values.
- **Throw `ArgumentException` for bad arguments**: empty keys for modifying operations, maps that do not exist in this version, undefined enum values, negative amounts, etc. (including `ArgumentNullException`, `ArgumentOutOfRangeException`).
  Lookups by key (`Items.Find`, `Quests.Find`, `Skills.Find`, `Enhancers.Find`, `Stores.Find`) treat an empty key as not found and return `null`.
- **Vanilla exceptions propagate unchanged**: CradleLoader does not intercept or swallow exceptions thrown by vanilla code.
- **Check object validity yourself**: there is no `IsValid` and no invalidation exception. Unity objects (the `M2Mover` family) compare `== null` as true after being destroyed;
  character objects are reused by vanilla object pools, and `Map2d` is the same object when reopened, so when holding vanilla objects across maps, subscribe to `MapChanged` / `MapClosed` / `WorldEnded` and clean up yourself.
- **Two game versions**: CradleLoader is built once per game version, and both builds have identical public signatures. Members of vanilla types may differ between the two versions;
  mods reference the game assemblies directly, and one `.cmod` targets one game version (`<GameVersion>` in About.xml); to support both versions, build one package for each.

## Callbacks

- All are C# static events (`EventHandler<T>`) with `sender` set to `null`; they are never unsubscribed automatically, so `-=` yourself when the mod unloads.
- **Synchronous dispatch**: most callbacks run when vanilla writes the value, inside the vanilla call stack, so vanilla objects in the payload are alive at that moment. `PlayerMapReady` runs from the loader's late frame pump.
  The cost is that subscribers run in the middle of vanilla logic: do not do heavy work in a callback, and do not trigger the same kind of event again from it; queue work that must wait for vanilla to finish to the next frame yourself.
- Each subscriber gets its own `try/catch`; exceptions go to the error log and affect neither other subscribers nor vanilla logic.
- "Value changed" events (balance, language, volume, weather, BGM, plugins, skills, character state, ...) compare the old and new values when the vanilla write method exits, and fire only if the value changed;
  changes made while a new game or a loaded save rebuilds the whole world are not published.
- **World lifecycle**: `WorldStarted` (`IsFromSave` tells a new game from a loaded save; loading from the game menu counts too) fires once after the save and inventory are in place,
  and the map opens afterwards: at that point the player is not in the map yet and `World.CurrentPlayer` is `null`; the player is placed after the map opens, so it may still be `null` in the `MapChanged` for the newly opened map.
  Null-check before touching the player, and retry on the next frame if it is `null`;
  `WorldEnded` fires before the current world is discarded on returning to the title or loading a save from the menu, paired with `WorldStarted`.
- **Maps**: `MapChanged` fires twice per map change: first (old map, `null`), then (`null`, new map); the opening one happens in the middle of the vanilla map change, and the player may not be in position yet.
  `MapClosed` fires when any map (including submaps) closes.
  `PlayerMapReady` runs from the loader's late frame pump once per current map entry, after the transfer and player placement.
- **Story events**: `EventOpened` / `EventClosed` come in pairs, with the vanilla `EvReader` as payload. Vanilla uses the same exit for finishing normally, being stopped and being switched away, so the event payload does not distinguish them.
- **Quests**: `QuestRemoved` fires only when a progress row is actually removed; `Quests.Remove(key, alsoFinished)` means the same as vanilla `QuestTracker.remove`:
  it always removes from the active list, and also from the finished list when `alsoFinished` is true.

## Menus

| Task | Use |
| --- | --- |
| Whether the game menu is open, current menu | `CLAPI.Game.Menu.IsOpen`, `CLAPI.Game.Menu.Current` (vanilla `UiGameMenu`) |
| Open the game menu | `CLAPI.Game.Menu.Open()` |
| Close the game menu | `CLAPI.Game.Menu.Current?.deactivate()` |
| Add a category to the game menu | `CLAPI.Game.Menu.AddCategory(...)` |
| Add a button to the title menu; a button that opens a window (cancel uses the game's cancel key, follows rebinding and gamepad, ignored during text input) | `CLAPI.MainMenu.AddButton(...)`; `CLAPI.MainMenu.AddWindowButton(name, new MainMenuWindow(open, isOpen, onCancel))` |
| Cancel among game actions (follows rebinding) | `CLAPI.Game.Input.WasPressed(GameInputAction.Cancel)` |

`Open` goes through the vanilla opening logic. After the request is accepted and before the menu actually opens, `IsOpen` is `false` and `Current` is `null`; rely on `Callbacks.GameMenuOpened` for when it really opens.

## Making effects follow vanilla characters

`Drawing.MapDrawTargets.Of(mover)` wraps a vanilla `M2Mover` (including `PR` and `NelEnemy`) as an `IMapDrawTarget` for effects and other target-positioned things;
once the character is destroyed or leaves the current map, the target reports "unavailable".
