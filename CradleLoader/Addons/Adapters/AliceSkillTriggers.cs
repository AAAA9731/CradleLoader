using System;
using System.Collections.Generic;
using CradleLoader.Addons.Authoring;
using HarmonyLib;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using XX;

namespace CradleLoader.Addons.Adapters
{
    /// <summary>
    /// Skill trigger keys (see <see cref="AddonSkillKeys"/>). After the game's <c>KEY.updatePressing</c>, each combination is checked and fires once on the frame all its keys are held.
    /// Game keys use the held state of the game's <c>KEY</c> (following key bindings and gamepad); keyboard keys read the Input System.
    /// Fires only while the player can control the character: a player exists, no menu UI is open (<c>IN.FlgUiUse</c>), no cutscene is running (<c>EV.isStoppingGameHandle</c>), and the console is closed.
    /// </summary>
    internal static class AliceSkillTriggers
    {
        private sealed class Trigger
        {
            internal string SkillId;
            internal string[] Buttons;
            internal AddonKeyModifiers Modifiers;
            internal Key[] KeyCodes;
            internal KeyControl[] Keys;
            internal bool WasComplete;
        }

        private static readonly Dictionary<string, Trigger> triggers = new Dictionary<string, Trigger>(StringComparer.Ordinal);

        /// <summary>Registers a skill's trigger combination; returns false if malformed (already validated when the definition was built).</summary>
        internal static bool Register(string skillId, string spec)
        {
            if (!AddonSkillKeys.TryParse(spec, out string[] buttons, out AddonKeyModifiers modifiers, out string[] keyNames))
            {
                return false;
            }

            var codes = new Key[keyNames.Length];
            for (int i = 0; i < keyNames.Length; i++)
            {
                if (!Enum.TryParse(keyNames[i], out Key code))
                {
                    return false;
                }

                codes[i] = code;
            }

            var trigger = new Trigger
            {
                SkillId = skillId,
                Buttons = buttons,
                Modifiers = modifiers,
                KeyCodes = codes,
                Keys = new KeyControl[codes.Length],
            };
            triggers[skillId] = trigger;
            return true;
        }

        private static void Evaluate(KEY input)
        {
            if (triggers.Count == 0)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            bool canAct = !DevConsole.ConsoleView.BlocksGameInput && API.GameBinding.Player != null
                && !IN.FlgUiUse.isActive() && !evt.EV.isStoppingGameHandle();
            foreach (Trigger trigger in triggers.Values)
            {
                bool complete = IsHeld(trigger, input, keyboard);
                if (complete && !trigger.WasComplete && canAct)
                {
                    AddonRuntime.TriggerSkill(trigger.SkillId);
                }

                trigger.WasComplete = complete;
            }
        }

        private static bool IsHeld(Trigger trigger, KEY input, Keyboard keyboard)
        {
            foreach (string button in trigger.Buttons)
            {
                if (ButtonState(input, button) <= 0f)
                {
                    return false;
                }
            }

            if (trigger.KeyCodes.Length == 0)
            {
                return trigger.Buttons.Length > 0;
            }

            if (keyboard == null)
            {
                return false;
            }

            // After the keyboard is unplugged and replugged, Keyboard.current is a new device and key controls must be fetched again.
            for (int i = 0; i < trigger.KeyCodes.Length; i++)
            {
                if (trigger.Keys[i] == null || trigger.Keys[i].device != keyboard)
                {
                    trigger.Keys[i] = keyboard[trigger.KeyCodes[i]];
                }

                if (!trigger.Keys[i].isPressed)
                {
                    return false;
                }
            }

            AddonKeyModifiers held = (keyboard.ctrlKey.isPressed ? AddonKeyModifiers.Ctrl : 0)
                | (keyboard.shiftKey.isPressed ? AddonKeyModifiers.Shift : 0)
                | (keyboard.altKey.isPressed ? AddonKeyModifiers.Alt : 0);
            return held == trigger.Modifiers;
        }

        /// <summary>The game's key counter: greater than 0 while held (the number of frames held), 0 when released, negative for presses cleared by the game (such as -1024).</summary>
        private static float ButtonState(KEY input, string button) => button switch
        {
            "z" => input.mvZ,
            "x" => input.mvX,
            "c" => input.mvC,
            "a" => input.mvA,
            "s" => input.mvS,
            "d" => input.mvD,
            "lsh" => input.mvLSH,
            "ta" => input.mvTA,
            "ba" => input.mvBA,
            "la" => input.mvLA,
            "ra" => input.mvRA,
            _ => 0f,
        };

        [HarmonyPatch(typeof(KEY), nameof(KEY.updatePressing))]
        private static class Patch_KEY_UpdatePressing_SkillTriggers
        {
            [HarmonyPostfix]
            private static void Postfix(KEY __instance)
            {
                // The key binding screen creates other KEY instances; only the one the game is using counts.
                if (__instance == IN.KA)
                {
                    Evaluate(__instance);
                }
            }
        }
    }
}
