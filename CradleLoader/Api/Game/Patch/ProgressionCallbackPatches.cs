using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using nel;
using CradleLoader.API;

namespace CradleLoader.API.Patch
{
    /// <summary><c>NelM2DBase.setSF</c> 只是转发到这一个方法（已核对），打这一处就够，不会双发。</summary>
    [HarmonyPatch(typeof(COOK), nameof(COOK.setSF))]
    internal static class Patch_COOK_setSF_Callbacks
    {
        [HarmonyPrefix]
        static void Prefix(string key, out int __state) => __state = COOK.getSF(key);

        [HarmonyPostfix]
        static void Postfix(string key, int __state)
        {
            int after = COOK.getSF(key);
            if (after != __state)
            {
                int before = __state;
                GameCallbackChannels.StoryFlagChanged.Publish(() => new StoryFlagChangedEventArgs(key, before, after));
            }
        }
    }

    /// <summary>
    /// 任务开始。原版只在 <c>updateQuest</c> 里、任务既不在进行中列表也不在已完成列表时才新建进度加入追踪，
    /// 且 <c>updateQuest</c> 从不移除进度，所以"调用前两张表里都没有、调用后有了"就是原版的开始条件。
    /// 阶段变化与完成由 <see cref="Patch_QuestTracker_PhaseWrites_Callbacks"/> 负责。
    /// </summary>
    [HarmonyPatch(typeof(QuestTracker), nameof(QuestTracker.updateQuest))]
    internal static class Patch_QuestTracker_updateQuest_Callbacks
    {
        [HarmonyPrefix]
        static void Prefix(QuestTracker __instance, string k, out bool __state)
            => __state = FindProgress(__instance, k) != null;

        [HarmonyPostfix]
        static void Postfix(QuestTracker __instance, string k, bool __state)
        {
            if (__state)
            {
                return;
            }

            QuestTracker.QuestProgress progress = FindProgress(__instance, k);
            if (progress != null)
            {
                int phase = progress.phase;
                GameCallbackChannels.QuestStarted.Publish(() => new QuestChangedEventArgs(k, progress, -1, phase));
            }
        }

        static QuestTracker.QuestProgress FindProgress(QuestTracker tracker, string k)
            => Find(tracker.AProg, k) ?? Find(tracker.AProgFinished, k);

        static QuestTracker.QuestProgress Find(List<QuestTracker.QuestProgress> list, string k)
        {
            if (list == null)
            {
                return null;
            }

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Q?.key == k)
                {
                    return list[i];
                }
            }

            return null;
        }
    }

    /// <summary>
    /// 任务阶段变化与完成。把 <see cref="QuestTracker"/> 里每一处 <c>QuestProgress.phase</c> 写入都换成 <see cref="SetPhase"/>：
    /// updateQuest、ProgressAnounce、收集物品检查（含物品不够时的阶段回退）、讨伐召唤、法杖伤害累计，以及以后版本新增的写入点，
    /// 都在原版真正改阶段的那一刻发事件。阶段值变了发 <c>Updated</c>；按原版 <c>QuestProgress.finished</c> 的判定
    /// 从未完成变成完成时再发 <c>Completed</c>。写入值不变时什么都不发。
    /// </summary>
    [HarmonyPatch]
    internal static class Patch_QuestTracker_PhaseWrites_Callbacks
    {
        static readonly FieldInfo PhaseField =
            AccessTools.Field(typeof(QuestTracker.QuestProgress), nameof(QuestTracker.QuestProgress.phase));

        /// <summary>扫描 QuestTracker 自己声明的全部方法，挑出写了 <c>phase</c> 的；不写死方法名，各游戏版本自动对齐。</summary>
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(typeof(QuestTracker)))
            {
                if (method.GetMethodBody() != null && WritesPhase(method))
                {
                    yield return method;
                }
            }
        }

        static bool WritesPhase(MethodBase method)
        {
            foreach (KeyValuePair<OpCode, object> instruction in PatchProcessor.ReadMethodBody(method))
            {
                if (instruction.Key == OpCodes.Stfld && Equals(instruction.Value, PhaseField))
                {
                    return true;
                }
            }

            return false;
        }

        [HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo hook = AccessTools.Method(typeof(Patch_QuestTracker_PhaseWrites_Callbacks), nameof(SetPhase));

            foreach (CodeInstruction instruction in instructions)
            {
                // stfld 与 SetPhase(progress, value) 消耗同样的栈，原地换掉即可，标签和异常块都保留在原指令上。
                if (instruction.StoresField(PhaseField))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = hook;
                }

                yield return instruction;
            }
        }

        /// <summary>替代原版的 <c>progress.phase = value</c>：先原样写入，再按前后差异发事件；发事件出错不影响原版流程。</summary>
        static void SetPhase(QuestTracker.QuestProgress progress, int value)
        {
            int previous = progress.phase;
            progress.phase = value;
            if (value == previous)
            {
                return;
            }

            try
            {
                string key = progress.Q.key;
                GameCallbackChannels.QuestUpdated.Publish(() => new QuestChangedEventArgs(key, progress, previous, value));

                // 与原版 QuestProgress.finished 同一判定：phase >= Q.end_phase。
                int end = progress.Q.end_phase;
                if (previous < end && value >= end)
                {
                    GameCallbackChannels.QuestCompleted.Publish(() => new QuestChangedEventArgs(key, progress, previous, value));
                }
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "Quest phase callback");
            }
        }
    }

    /// <summary>
    /// 任务被移除。原版 <c>remove(k, consider_finished)</c> 总是从进行中列表删，第二个参数为真时<b>连已完成列表也删</b>；
    /// 什么都没删到（任务不在被查的列表里）时不发。前缀记下删之前查得到的那一行进度，后缀确认它确实不在了再发。
    /// </summary>
    [HarmonyPatch(typeof(QuestTracker), nameof(QuestTracker.remove), new[] { typeof(string), typeof(bool) })]
    internal static class Patch_QuestTracker_remove_Callbacks
    {
        [HarmonyPrefix]
        static void Prefix(QuestTracker __instance, string k, bool consider_finished, out QuestTracker.QuestProgress __state)
            => __state = Find(__instance.AProg, k) ?? (consider_finished ? Find(__instance.AProgFinished, k) : null);

        [HarmonyPostfix]
        static void Postfix(QuestTracker __instance, string k, QuestTracker.QuestProgress __state)
        {
            if (__state == null || __instance.AProg.Contains(__state) || __instance.AProgFinished.Contains(__state))
            {
                return;
            }

            GameCallbackChannels.QuestRemoved.Publish(() => new QuestRemovedEventArgs(k, __state));
        }

        static QuestTracker.QuestProgress Find(List<QuestTracker.QuestProgress> list, string k)
        {
            if (list == null)
            {
                return null;
            }

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Q?.key == k)
                {
                    return list[i];
                }
            }

            return null;
        }
    }
}
