# Mod console

An in-game command console for mod authors to test content: give items, equip plugins, learn skills, read and write any static member, run command files.

## Opening

Settings → Mod settings → CradleLoader:

- **Mod console**: must be on before the console can be opened; off by default.
- **Console key**: the key that opens and closes it, default `` ` ``, or F1–F12, Insert. When the key is `` ` ``, it types the character if the input line has text and only closes when the input line is empty; Esc always closes it.
- **Log in console**: which messages from `BepInEx/LogOutput.log` also show in the console (None / Errors / Warnings and errors / Everything), default Warnings and errors.

The console covers the top half of the screen and works both on the title screen and in game. While it is open the game receives no key input, as when a vanilla input field has focus; the game itself keeps running. The mouse pointer is always shown while it is open, and the previous visibility and lock state are restored when it closes.

| Key | Action |
| --- | --- |
| Enter | Run |
| Tab / Shift+Tab | Complete command names, arguments (item keys, Addons ids, enum values), and types and members for get/set/call; press repeatedly to cycle |
| ↑ ↓ | Command history, stored in `BepInEx/config/CradleLoader/console_history.txt` |
| PgUp / PgDn, mouse wheel | Scroll the output |
| Ctrl+L | Clear the screen |

Arguments are separated by spaces; wrap arguments containing spaces in double quotes (write quotes inside as `\"`); separate several commands on one line with `;`.

## Debug window

While the console is open, a **Debug** window appears below it and closes together with the console. By default the window is about 60% of the screen wide, right below the console; drag the title bar to move it and the bottom-right corner to resize, within the screen. The left column lists the available pages, and the current page is on the right.

| Page | Content |
| --- | --- |
| Game | Map, player position (tiles), HP / MP / EP, state, staff, selected magic (custom magic marked `(custom)`), frame count, FPS, time scale, and the enemies still alive on this map (up to 40 rows, with HP and distance). **Heal** runs `heal`; **Copy position** copies the map key and coordinates to the clipboard |
| Addons | Items, plugins and skills registered by mods, filtered by id (up to 150 rows). Items have **Give**, and staffs also **Equip** (grade 0); plugins have **Get**, **Equip** (`plugin <id> On`), **Unequip** (`plugin <id> Off`); skills have **Learn**, **On**, **Off**. **Give** and the plugin and skill buttons run the corresponding commands, with results printed in the console and a line under the list showing `Ran: …` or `Failed: …`; the staff **Equip** does not go through a command but equips directly, and that line shows `Equipped …` or `Could not equip …`. The buttons are unavailable without a player |
| Magic | Registered custom magic: Id, name, MGKIND (read-only) |
| Particles | `.ceffect` files registered by loaded mods: sections listed per file, previewed in an isolated offscreen view, with source; see [Custom particle effects](../Particles/README.md) |
| Map | Export the current map as PNG (optionally with characters and enemies), and CMap debugging: list loaded maps, reload and enter, copy XML |

## Commands

`help` lists all commands (including those added by mods); `help <command>` shows how to use one.

| Command | Action |
| --- | --- |
| `give <item> [count=1] [grade=0]` | Gives the player items, as if picked up (counts as obtained and triggers Addons "item obtained"), but without the pickup popup |
| `take <item> [count=1]` | Takes items from the player's inventory |
| `use <item> [grade=0]` | Uses an item as the player would, with effects applied as usual (it need not be in the inventory and is not consumed) |
| `items [filter]` | Lists items whose key or name contains filter; Addons items show their id |
| `addons` | Lists Addons items, plugins, skills and their states |
| `plugin <id> [Show\|Get\|Drop\|On\|Off]` | Shows, obtains, drops, equips or unequips an Addons plugin |
| `skill <id> [Show\|Learn\|Forget\|On\|Off\|Trigger]` | Shows, learns, forgets, turns on or off an Addons skill, or triggers it as if its trigger keys were pressed |
| `heal` | Fully restores HP and MP, and resets EP to zero |
| `money [amount]` | Shows gold, or adds amount (negative spends); changing it requires being in game |
| `flag <key> [true\|false]` | Shows or sets a story flag; only flags defined by the game version can be set |
| `map [key]` | Shows the current map, or switches to it directly (no transition; the player is placed at the map's start point) |
| `get <path>` / `set <path> <value>` / `call <path> [args...]` | Read a field or property, write a field or property, call a method |
| `members <path> [filter]`, `find <text>` | List members, find types by name |
| `run <file>` | Run the commands in a text file |
| `mods`, `errors`, `log [level]`, `echo`, `clear` | Mod list, errors of this run, log level (shows the current one, or changes it with an argument), print, clear the screen |

Item arguments can be a vanilla key, an Addons item / plugin / skill id (a plugin gives the plugin item, a skill gives the skill book), or an item name; a partial name must match exactly one item.

`give`, `take`, `use`, `heal` and `flag` require being in game (loaded save or new game); so do `money` and `map` with arguments.

### Paths for get / set / call

A type name (full or short) followed by `.member` and `[index]`; both public and non-public members are accessible; `_` is the result of the previous `get` / `call`.

```
get MTR.AItemIcon.Length
get NelItem.OData["fruit_mushroom"].price
set NelItem.OData["fruit_mushroom"].price 999
call CradleLoader.CLAPI.Game.Economy.Add Gold 100
get CLAPI.Game.World.CurrentPlayer
members _ hp
```

When a short name matches several types, the game's and CradleLoader's are preferred; if still ambiguous, the candidates are listed so you can write the full name. Indexes into arrays and lists can be negative (counting from the end). Argument types that can be written: strings, numbers (integers can use `0x`), `bool` (true/false, on/off, yes/no, 1/0), enum names, colors (`#RRGGBB`), items, and `null`.

### Command files

`run tests.txt` runs `BepInEx/config/CradleLoader/tests.txt` (an absolute path also works), one command per line, with lines starting with `#` as comments. `wait 30` waits 30 frames, `wait 1.5s` waits 1.5 seconds. When a command returns a coroutine (e.g. the file `run`s another file), the next line runs after it finishes.

```
# get a berry, eat it, check whether the skill was learned
give mymod.glowberry
use mymod.glowberry
wait 5
skill mymod.nightsight
```

## Adding commands from mods

Mark a static method with `[CLCommand]` (`CradleLoader.DevConsole`). Mod assemblies not yet scanned are scanned when a command is used; mods loaded later are scanned the next time a command is used.

```csharp
using CradleLoader.DevConsole;

static class MyCommands
{
    [CLCommand("mymod.spawn", Description = "Spawn slimes next to the player.")]
    static string Spawn(int count = 1, bool angry = false)
    {
        // ...
        return $"spawned {count}";
    }
}
```

- Arguments are converted from the command line according to the method signature, with the same types as above; those with default values can be omitted; when the last parameter is `params string[]`, it takes all the rest.
- Non-null return values are printed; an `IEnumerator` return value runs as a coroutine (`yield return null` waits a frame, etc.).
- Thrown exceptions are shown in red with the call stack.
- Command names are case-insensitive; prefixing them with the mod name is recommended. On a name clash, the one scanned later overrides the earlier, with a warning in the log. A command registered with `Register` is never overridden; the `[CLCommand]` one with the same name is ignored (also with a warning).

Commands can also be registered and run from code:

| Member | Action |
| --- | --- |
| `CLAPI.DevConsole.Register(name, description, handler, usage)` | Registers a command; handler receives the split argument array; `help` shows the name of the mod that registered it |
| `CLAPI.DevConsole.Execute(line)` | Runs a command line, returning true if everything succeeded; works even when the console is not open |
| `CLAPI.DevConsole.Print` / `Warn` / `Error` | Writes a line to the console |
| `CLAPI.DevConsole.IsEnabled` / `IsOpen` | Whether it is enabled in settings, whether the window is open |
