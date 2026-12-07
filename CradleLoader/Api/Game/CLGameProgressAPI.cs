using nel;
using XX;

namespace CradleLoader
{
    public static partial class CLAPI
    {
        public static partial class Game
        {
            /// <summary>
            /// Story progress: named global flags (the game's GFB), named global counters (GFC), story flags (SF) and main progress (PVV).
            /// All are written to the save and do not roll back on scene, event or map changes; write methods return whether they actually wrote.
            /// </summary>
            /// <remarks>
            /// GFB and GFC are bit arrays underneath, with key names mapped to indices through a name table; an unregistered key lands on an undefined index and corrupts other flags, so write methods check the key name first and do not write when it is undefined.
            /// SF is a string-keyed dictionary without that restriction; any change to SF (by anyone) publishes <c>CLAPI.Game.Callbacks.StoryFlagChanged</c>.
            /// </remarks>
            public static class Progress
            {
                /// <summary>Whether the global flag system is initialized; it is empty before a load, and reads and writes have no effect.</summary>
                public static bool IsReady => GF.initted;

                // ---- Named global flags (the game's GFB) ----

                /// <summary>Whether the current game version defines this flag key name.</summary>
                public static bool IsFlagDefined(string key) => !string.IsNullOrEmpty(key) && GF.Onamed_b.ContainsKey(key);

                /// <summary>Reads a named global flag; <c>false</c> when the key name is undefined.</summary>
                public static bool GetFlag(string key)
                    => IsFlagDefined(key) && IsReady && GF.getB(key);

                /// <summary>Writes a named global flag and returns whether it was actually written; when the key name is undefined nothing is written and <c>false</c> is returned.</summary>
                public static bool SetFlag(string key, bool value)
                    => IsFlagDefined(key) && IsReady && Run(() => GF.setB(key, value));

                // ---- Named global counters (the game's GFC) ----

                /// <summary>Whether the current game version defines this counter key name.</summary>
                public static bool IsCounterDefined(string key) => !string.IsNullOrEmpty(key) && GF.Onamed_c.ContainsKey(key);

                /// <summary>Reads a named global counter; <c>0</c> when the key name is undefined. Counters are unsigned in the game.</summary>
                public static uint GetCounter(string key)
                    => IsCounterDefined(key) && IsReady ? GF.getC(key) : 0u;

                /// <summary>Writes a named global counter and returns whether it was actually written; does nothing when the key name is undefined.</summary>
                public static bool SetCounter(string key, uint value)
                    => IsCounterDefined(key) && IsReady && Run(() => GF.setC(key, value));
                // ---- Story flags (the game's SF) ----

                /// <summary>Reads a story flag's integer value; <c>0</c> when the key does not exist. Story flag keys need not be predefined.</summary>
                public static int GetStoryFlag(string key)
                    => string.IsNullOrEmpty(key) || COOK.Osf == null ? 0 : COOK.getSF(key);

                /// <summary>
                /// Writes a story flag and returns whether it was actually written; the change publishes <c>CLAPI.Game.Callbacks.StoryFlagChanged</c>.
                /// The game stores it as a byte and clamps the value to 0–255 before writing, so out-of-range values would silently become the bound; here they are rejected and not written.
                /// </summary>
                /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="value"/> is not within 0–255.</exception>
                public static bool SetStoryFlag(string key, int value)
                {
                    if (value < 0 || value > 255)
                    {
                        throw new System.ArgumentOutOfRangeException(nameof(value), value, "Story flags are stored as bytes; the value must be 0 to 255.");
                    }

                    return !string.IsNullOrEmpty(key) && COOK.Osf != null && Run(() => COOK.setSF(key, value));
                }

                // ---- Main progress (the game's PVV) ----

                /// <summary>Advances main progress and returns whether it was actually written.</summary>
                /// <remarks>
                /// Always calls the game's <c>PVV</c> in non-absolute mode. <c>PVV_ABSOLUTE</c> uses the same method's second parameter; its meaning is unverified, so it is not exposed.
                /// </remarks>
                public static bool SetMainProgress(int value)
                    => value >= 0 && IsReady && Run(() => GF.setPVV(value, false));

                /// <summary>Wraps a write as an expression: returns <c>true</c> after writing; vanilla exceptions propagate as is.</summary>
                static bool Run(System.Action write)
                {
                    write();
                    return true;
                }
            }
        }
    }
}
