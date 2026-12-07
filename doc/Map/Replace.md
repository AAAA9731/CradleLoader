# Replacing maps with .cmap

`MapAPI.Replace.Map` replaces a map in the game with a `.cmap`. The replacement happens when the game reads the map body, without changing game files. The replaced map can be a vanilla map or a custom map registered with `[CLCmap]`.

## Usage

```csharp
using CradleLoader.Map;

// Register: key is the map key to replace, cmapXml is the XML text of the .cmap
MapReplacement handle = MapAPI.Replace.Map("house_noelroom", MyHouse.Xml);

// Release when unloading
handle.Dispose();
```

There is also an overload with the same name, `Map(string key, CmapDocument document, int priority = 0)`, which takes an already parsed document.

- The owner is the caller's assembly; it is what `handle.Owner` and the debug page show.
- The document is copied at registration; later changes to the original object do not affect the rule.
- When the document's `Key` differs from the `key` argument, the argument wins; the key in the document is ignored and an Info log entry is written.
- When the document is invalid (XML parsing fails or `Validate` does not pass), `CmapFormatException` is thrown immediately and nothing is registered.
- Both registering and releasing must be called on the game's main thread.

`MapAPI.Replace.Rules` returns all rules ever registered, in registration order, including shadowed and released ones.

## Priority

The same key can have several rules. The one in effect is the unreleased rule with the highest `priority`; with equal `priority`, the one registered later wins. Shadowed rules are kept and take effect automatically once the winner is removed.

When the same key has several active rules at once, every rule change logs a Warning listing the owners and the winner.

## Scripts

When the `.cmap`'s `Script` is not empty, the rule also replaces the map script (vanilla `m2d/<key>.cmd`). `handle.ReplacesScript` tells whether it does.

- Winning rule with a script: the rule's script is what is read on entering the map, and `@name` inlines also take it from there.
- Winning rule without a script: the script is still read from the vanilla `.cmd`. Marker bindings of the vanilla map usually still apply, so a map derived from a vanilla map can keep using those markers.

## When it takes effect

- Registered before the world loads (e.g. when the plugin starts), the replacement is already in effect when the first map is entered.
- Registering or releasing while a world is loaded: for maps whose body has not been read yet this time, the new content is read the first time the map is entered; for maps already read, it takes effect on the next world entry (loading a save, or returning to the title and entering again), and an Info log entry is written.
  Reason: a map body is read only once per world, and the vanilla world map also caches the map objects of neighboring maps, so it cannot be swapped out within the world.
- Scripts are reread every time a map is entered and are not subject to the limitation above.

## Failures

When compiling or writing the map body fails, the error is recorded in `handle.LastError` and the map is read as vanilla. The Replacements block of the CMap Debug page in the debug window lists each rule's key, owner, priority, state (Active, Shadowed, Disposed), whether it has a script, and the latest error.
