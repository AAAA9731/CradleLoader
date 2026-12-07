using System;
using nel;
using CradleLoader.API;

namespace CradleLoader
{
    public static partial class CLAPI
    {
        public static partial class Game
        {
            /// <summary>
            /// Vanilla autosave entry: asks the game to autosave right away; the write completes before the call returns.
            /// Putting a mod's own data into the save file is a different entry point, <see cref="CLAPI.Save"/>.
            /// </summary>
            public static class Save
            {
                /// <summary>Requests an autosave and returns whether the game accepted the request; <c>false</c> when the world is not built yet or the game refuses. Force mode requires the caller to make sure the game state is safe first.</summary>
                /// <exception cref="ArgumentException"><paramref name="mode"/> is not a value defined by the enum.</exception>
                public static bool RequestAutosave(GameAutosaveMode mode = GameAutosaveMode.Normal)
                {
                    if (!Enum.IsDefined(typeof(GameAutosaveMode), mode))
                    {
                        throw new ArgumentException($"Unknown autosave mode: {mode}.", nameof(mode));
                    }

                    NelM2DBase game = GameBinding.NelM2D;
                    return game != null
                           && COOK.autoSave(game, is_bench: mode == GameAutosaveMode.Bench, force: mode == GameAutosaveMode.Force) != null;
                }
            }

            /// <summary>Query entry for the game's store catalog (<c>StoreManager</c>); the store catalog is a process-level object that stays once built.</summary>
            public static class Stores
            {
                /// <summary>Gets a vanilla store by stable store key; <c>null</c> when this version has no such store (nothing is written to the game log).</summary>
                public static StoreManager Find(string storeKey)
                    => string.IsNullOrEmpty(storeKey) ? null : StoreManager.Get(storeKey, no_error: true);
            }
        }
    }
}
