# Content

Content registration helpers shared by the modules, namespace `CradleLoader.Content`: scan for registrar classes by attribute, register content by key and handle duplicate keys.
Localization (`.clang`), AI (`.cai`, `.cnpc`) and Addons (items, plugins, skills) all use them.
Both types are internal to the loader (`internal`); mods cannot call them directly. This page is for loader maintainers.

## Scanning registrar classes: `ContentRegistrarScanner`

```csharp
int count = ContentRegistrarScanner.ScanAndRun<MyAutoRegistrationAttribute, IMyRegistrar>(
    (registrar, type) => registrar.Register(/* your own registration protocol */));
```

Finds classes marked with `TAttr` in the assemblies of all loaded plugins. Abstract classes, interfaces and classes that do not implement `TRegistrar` are skipped; each of the rest is instantiated (non-public constructors are allowed) and passed to the callback.
An error in one class does not affect the others; without `onError`, errors are reported through `CLAPI.Errors.Report`. Returns the number of classes processed successfully.

## Registering by key: `ContentCatalog<TKey, TValue>`

`TryRegister(key, value, source)` registers one entry; `source` identifies where it comes from (a mod, a file, etc.).

- The same source registering the same key again: the old value is overwritten and `true` is returned; if `onSameSourceOverwrite` is given, it receives a notice.
- A different source registering the same key is a conflict, handled by the `ContentConflictPolicy` chosen at construction:
  - `ThrowImmediately` (default): throws `InvalidOperationException`.
  - `KeepFirst`: returns `false` and keeps the first registration; the caller handles the conflict.

Other members: `TryGet`, `Remove`, `Snapshot` (a copy of the current content).
