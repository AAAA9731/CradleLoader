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
    /// 技能触发键（见 <see cref="AddonSkillKeys"/>）。原版 <c>KEY.updatePressing</c> 之后检查每个组合，组合全部按住的那一帧触发一次。
    /// 游戏按键取原版 <c>KEY</c> 的按住状态（跟随按键设置和手柄），键盘键读 Input System。
    /// 玩家能操作角色时才触发：有玩家、没开菜单界面（<c>IN.FlgUiUse</c>）、没在演出中（<c>EV.isStoppingGameHandle</c>）、控制台没开。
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

        /// <summary>登记技能的触发组合；写法不对时返回 false（定义构建时已经校验过）。</summary>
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

            // 键盘拔插后 Keyboard.current 是新设备，按键控件要重新取。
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

        /// <summary>原版的按键计数：按住时大于 0（按住的帧数），松开为 0，被原版清掉的按下为负（如 -1024）。</summary>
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
                // 按键设置界面会建别的 KEY 实例，只看游戏正在用的那个。
                if (__instance == IN.KA)
                {
                    Evaluate(__instance);
                }
            }
        }
    }
}
