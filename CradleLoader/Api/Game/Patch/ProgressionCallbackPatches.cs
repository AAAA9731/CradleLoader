using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using nel;
using CradleLoader.API;

namespace CradleLoader.API.Patch
{
    /// <summary><c>NelM2DBase.setSF</c> only forwards here, so patching this one is enough and nothing is published twice.</summary>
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
    /// Quest start. Vanilla creates progress and adds it to tracking only in <c>updateQuest</c>, when the quest is in neither the active list nor the finished list,
    /// and <c>updateQuest</c> never removes progress, so "in neither table before the call, present after" is exactly the vanilla start condition.
    /// Phase changes and completion are handled by <see cref="Patch_QuestTracker_PhaseWrites_Callbacks"/>.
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
    /// Quest phase changes and completion. Every <c>QuestProgress.phase</c> write in <see cref="QuestTracker"/> is replaced with <see cref="SetPhase"/>:
    /// updateQuest, ProgressAnounce, item collection checks (including phase rollback when items are short), subjugation summons, staff damage totals, and write points added in later versions
    /// all publish at the moment vanilla actually changes the phase. A changed phase value publishes <c>Updated</c>; going from unfinished to finished by vanilla's <c>QuestProgress.finished</c> check
    /// also publishes <c>Completed</c>. Nothing is published when the written value is unchanged.
    /// </summary>
    [HarmonyPatch]
    internal static class Patch_QuestTracker_PhaseWrites_Callbacks
    {
        static readonly FieldInfo PhaseField =
            AccessTools.Field(typeof(QuestTracker.QuestProgress), nameof(QuestTracker.QuestProgress.phase));

        /// <summary>Scans all methods QuestTracker itself declares and picks those that write <c>phase</c>; no hard-coded method names, so each game version lines up automatically.</summary>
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
                // stfld and SetPhase(progress, value) consume the same stack, so swap in place; labels and exception blocks stay on the original instruction.
                if (instruction.StoresField(PhaseField))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = hook;
                }

                yield return instruction;
            }
        }

        /// <summary>Replaces vanilla <c>progress.phase = value</c>: writes as is, then publishes events based on the difference; errors while publishing do not affect the vanilla flow.</summary>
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

                // Same check as vanilla QuestProgress.finished: phase >= Q.end_phase.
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
    /// Quest removed. Vanilla <c>remove(k, consider_finished)</c> always removes from the active list, and also from the finished list when the second argument is true;
    /// nothing is published if nothing was removed. The prefix records the progress row found before removal, and the postfix publishes after confirming it is really gone.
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
