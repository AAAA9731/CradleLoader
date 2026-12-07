using CradleLoader.API;

namespace CradleLoader.Crafting
{
    /// <summary>Startup entry for custom crafting recipes: scans recipe tables and, on each world entry, adds the recipe books known from the start.</summary>
    internal static class CraftingModule
    {
        internal static void Initialize()
        {
            // The install patch may run before the startup scan (it scans on its own); scanning again here would lose the install state.
            CraftRegistry.EnsureScanned();
            CLAPI.Game.Callbacks.WorldStarted += OnWorldStarted;
        }

        // Game callbacks fire synchronously inside the vanilla call stack; adding books changes the valuables inventory, so defer it to CradleLoader's next per-frame dispatch (same as Addons).
        static void OnWorldStarted(object sender, WorldStartedEventArgs data)
            => Infra.CallbackRuntime.Enqueue(CraftingStore.GrantStartRecipes);
    }
}
