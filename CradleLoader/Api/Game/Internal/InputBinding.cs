using System;

namespace CradleLoader.API
{
    /// <summary>
    /// Maps input actions to the game's internal key slots (<c>KEY.mv*</c>) and records hold duration when the game rewrites key slots, for reading on release.
    /// </summary>
    internal static class InputBinding
    {
        static readonly GameInputAction[] AllActions = (GameInputAction[])Enum.GetValues(typeof(GameInputAction));

        /// <summary>Frames each action was held at the end of its last hold.</summary>
        static readonly int[] lastHeld = new int[AllActions.Length];

        /// <summary>Frames each action has been held this frame, used to freeze the value above on the release frame.</summary>
        static readonly int[] currentHeld = new int[AllActions.Length];

        /// <summary>Pressed state at the last comparison, used to publish the two static callbacks <c>ActionPressed</c>/<c>ActionReleased</c>.</summary>
        static readonly bool[] wasDown = new bool[AllActions.Length];

        internal static int LastHeldFrames(GameInputAction action)
        {
            int i = (int)action;
            return i >= 0 && i < lastHeld.Length ? lastHeld[i] : 0;
        }

        /// <summary>Gets an action's raw mv value; 0 (treated as not pressed) when the key binding object is unavailable.</summary>
        internal static float Value(GameInputAction action)
        {
            XX.KEY ka = GameBinding.KeyAssign;
            if (ka == null)
            {
                return 0f;
            }

            switch (action)
            {
                case GameInputAction.Left: return ka.mvLA;
                case GameInputAction.Right: return ka.mvRA;
                case GameInputAction.Up: return ka.mvTA;
                case GameInputAction.Down: return ka.mvBA;
                case GameInputAction.Jump: return ka.mvJUMP;
                case GameInputAction.Run: return ka.mvRUN;
                case GameInputAction.Check: return ka.mvCHECK;
                case GameInputAction.Menu: return ka.mvMENU;
                case GameInputAction.Submit: return ka.mvSUBMIT;
                case GameInputAction.Cancel: return ka.mvCANCEL;
                case GameInputAction.TabLeft: return ka.mvLTAB;
                case GameInputAction.TabRight: return ka.mvRTAB;
                case GameInputAction.Add: return ka.mvADD;
                case GameInputAction.Remove: return ka.mvREM;
                case GameInputAction.ButtonZ: return ka.mvZ;
                case GameInputAction.ButtonX: return ka.mvX;
                case GameInputAction.ButtonC: return ka.mvC;
                case GameInputAction.ButtonA: return ka.mvA;
                case GameInputAction.ButtonS: return ka.mvS;
                case GameInputAction.ButtonD: return ka.mvD;
                case GameInputAction.Shift: return ka.mvLSH;
                default: return 0f;
            }
        }

        /// <summary>
        /// Called by <see cref="InputWatch"/> after the game rewrites key slots: the game's per-frame <c>KEY.updatePressing</c> produces presses and releases,
        /// and the key-clearing methods (focus loss, menu switch, forced clear) also turn holds into releases.
        /// When <paramref name="publish"/> is <c>false</c>, only bookkeeping is done and no callbacks fire.
        /// </summary>
        internal static bool Observe(bool publish)
        {
            if (GameBinding.KeyAssign == null)
            {
                return false;
            }

            for (int i = 0; i < AllActions.Length; i++)
            {
                GameInputAction action = AllActions[i];
                float v = Value(action);
                bool down = v > 0f;

                if (down)
                {
                    currentHeld[i] = (int)v;
                }

                if (down == wasDown[i])
                {
                    continue;
                }

                wasDown[i] = down;

                if (down)
                {
                    if (publish)
                    {
                        GameCallbackChannels.ActionPressed.Publish(() => new ActionPressedEventArgs(action));
                    }
                }
                else
                {
                    int held = currentHeld[i];
                    lastHeld[i] = held;
                    currentHeld[i] = 0;
                    if (publish)
                    {
                        GameCallbackChannels.ActionReleased.Publish(() => new ActionReleasedEventArgs(action, held));
                    }
                }
            }

            return true;
        }
    }
}
