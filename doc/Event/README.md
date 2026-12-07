# Event extensions

Adds commands to vanilla event scripts (`.cmd`). This is not a new scripting language: vanilla syntax, variables, labels and vanilla commands all stay the same; there are just three extra built-in commands, plus an entry point for mods to register new commands.

## Where event scripts come from

- Vanilla events: `evt/<name>.cmd`; vanilla map scripts: `m2d/<mapKey>.cmd`.
- The content of `<script>` in a `.cmap` is written to `m2d/<mapKey>.cmd` by CradleLoader when compiling the map and read when entering the map.

The extra commands are written in these scripts, the same way as vanilla commands.

## Built-in commands

### TX_LOAD

Overrides game text with text in tx*.txt format. The body is given as a heredoc starting with `<<<`, up to a line containing only `EOF;`.

```
TX_LOAD <<<EOF
&&my_key Single-line text
/* ___ my_long ___ */
First line of multi-line text
Second line of multi-line text
EOF;
TX_BOARD my_key
```

- The third word is the language key; when omitted or `*`, all languages are written: `TX_LOAD <<<EOF zh`.
- Overrides last for the game session. Starting a new game or loading a save clears them and restores the original text.
- Running the same body repeatedly does not stack.

### PIC_LOAD

Registers a mod resource as a vanilla picture, to be shown with `PIC` afterwards.

```
PIC_LOAD <id> <ModId>/<path> [origin_x origin_y]
PIC &1 <id>
```

- `<ModId>/<path>` is the id of the mod resource, e.g. `MyMod/pics/x`. The extension can be omitted from the path.
- The mod must mount its resource folder first: `CLAPI.Res.For("MyMod").MountDefault();`. The mount must be written in the mod's own code.
- `origin_x origin_y` are optional: the origin offset of the image, corresponding to x and y of the vanilla picture layer.
- `<id>` cannot share a name with a vanilla picture. Running again with the same `<id>` replaces the image.

### CL_RECIPE_UNLOCK

Teaches the player a mod recipe (puts a recipe book into the valuables without an "obtained" popup). See the "Event command" section of [Custom crafting recipes](../Crafting/README.md).

```
CL_RECIPE_UNLOCK <recipe key>
```

- The recipe key is the result of `CLAPI.Crafting.KeyOf(modId, recipeId)` (mod recipes look like `my_mod__apple_pie`), or the key of a vanilla recipe.
- If the recipe does not exist or the world has not started, a warning is written to the event log. An already learned recipe is not an error.

## Registering commands from mods

### Annotated methods

```csharp
using CradleLoader;
using CradleLoader.Events;

public static class MyMod
{
    [CLEventCommand("MYMOD_SAY")]
    public static EventCommandResult Say(string[] args)
    {
        if (args.Length == 0)
        {
            return EventCommandResult.Error;
        }

        CLAPI.DevConsole.Print(string.Join(" ", args));
        return EventCommandResult.Done;
    }
}
```

In a script, `MYMOD_SAY hello world` gives the handler `args = { "hello", "world" }`.

### Registering in code

```csharp
CLAPI.Events.RegisterCommand("MYMOD_SAY", args => EventCommandResult.Done);
```

`RegisterCommand` returns a `bool`; when registration fails (same name as a vanilla or built-in command, or already registered), it returns `false` and logs an error. An empty name or one with characters other than A-Z, 0-9 and underscore throws `ArgumentException`.

### Rules

- Annotated methods must be `public static EventCommandResult MethodName(string[] args)`. Methods with a wrong signature, that are not `public static`, or that are generic are logged as errors (with the full method name) at startup and skipped.
- Mod assemblies are scanned only once, when CradleLoader starts. Annotated methods in assemblies loaded later are not registered; registering in code has no such limit.
- Command names are case-insensitive and stored in uppercase. Only A-Z, 0-9 and underscore; they cannot share a name with vanilla or built-in commands, or with other mods' commands.
- The arguments are the part after the command name, the same as vanilla commands receive: spaces, tabs and commas are all separators, `$variable` is replaced with its value first, and everything after `//` is a comment.
- The handler's return value decides how the script continues:

| Return value | Meaning |
| --- | --- |
| `Done` | Handled; the script continues to the next line. |
| `NotHandled` | Not handled; passed back to vanilla. If vanilla does not recognize it either, it is reported as an unknown command. |
| `Wait` | The script stays on this line, and the vanilla event loop calls the handler again repeatedly (about once per frame; the first retry may be in the same frame as the first run) until it returns another value, then the script continues to the next line. To wait for a time, track the time or frame count yourself. Returning `NotHandled` while waiting also continues to the next line (it can no longer be passed back to vanilla at that point). |
| `Error` | Logs an error with the command name and arguments; the script continues to the next line. |

- Exceptions thrown by the handler are reported through `CLAPI.Errors` and treated as `Error`; the script is not interrupted.

## Limitations

- Commands hook into the listener of vanilla map events (`NelM2DEventListener`) and only work in the events it handles.
- Handlers only get string arguments; parse numbers yourself.
- There is no prefetch phase: mod commands run only when the script reaches that line, never ahead of time. `TX_LOAD` and `PIC_LOAD` are exceptions; they are also processed during prefetch.
- The reserved name list comes from the case labels of event commands in the decompiled vanilla code, taking the union of 0.29 and 0.30. If vanilla adds commands not on the list, a mod might use the same name.
- 0.29 and 0.30 use the same code, and the hooked method signatures are the same in both versions.
