# CradleLoader in-game tests

`cltest.main` is a .cmod mod package; once installed in the game it runs the tests in `Src\` and writes the results to `BepInEx\CLTest-report.txt`.

Only the tests currently being verified live here: for whatever needs testing, write a separate test file for it, and move the file out when done, rather than accumulating a full suite that runs every time. Normally `Src\` only holds the test framework: `Framework.cs` (`[Test]`, `Check`, `Wait`, the runner) and `TestMod.cs` (entry point, panel, report).

## Writing tests

Create a file in `Src\` and mark static methods with `[Test(Stage.Startup or Stage.World, "name")]`. Startup runs on the title screen; World runs after the player loads a save or starts a new game; without World tests, it ends once Startup finishes.

Methods can return `void`, or `IEnumerator` to wait across frames (`yield return null` waits one game frame, `yield return Wait.Until(...)` waits for a condition). Frames are always the game's logic frames (`IN.totalframe`): with vsync on there are fewer of them than render frames, and `Wait.Frames`, `Wait.Until` and `TimeoutFrames` all count them. Assert with `Check.*` and skip with `Check.Skip`; tests that change game state restore it in `finally`. When player action is needed, assign `TestMod.Hint` and it is shown on the panel.

Tests can access CradleLoader's internal members (the project publicizes CradleLoader with Publicizer).

## Deploying

```
.\deploy.ps1                                   # deploy CradleLoader itself first
dotnet build tests\InGameTests -t:DeployTests  # then put in the test package
```

`DeployTests` copies `CLTest.Main.cmod` into the game's `Mods\`, and the preloader installs it on the next launch.

## Running

1. Start the game; the test panel appears in the top-left corner, and the Startup stage runs first on the title screen.
2. When there are World stage tests, load a save or start a new game as the panel prompts.
3. It is finished when the panel shows "All done". Results are also written to `BepInEx\LogOutput.log` (starting with `[CLTest]`).

## Cleanup

```
dotnet build tests\InGameTests -t:RemoveTests
```

Deletes `CLTest.Main.cmod` from `Mods\`; the preloader removes the files it installed on the next launch. If tests changed settings, delete `BepInEx\config\CradleLoader\cltest.cfg` by hand.
