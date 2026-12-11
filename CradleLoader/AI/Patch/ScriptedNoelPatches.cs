using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using m2d;
using nel;

namespace CradleLoader.AI;

[HarmonyPatch(typeof(Map2d), nameof(Map2d.assignCenterPlayer), typeof(M2MoverPr))]
internal static class Patch_ScriptedNoel_CenterPlayer
{
    static bool Prefix(M2MoverPr __0) => __0 is not ScriptedNoel;
}

[HarmonyPatch(typeof(M2RebagachaAnnounce), nameof(M2RebagachaAnnounce.initG))]
internal static class Patch_ScriptedNoel_Rebagacha
{
    static bool Prefix() => !ScriptedNoel.IsAppearing;
}

[HarmonyPatch]
internal static class Patch_ScriptedNoel_Inputs
{
    enum Edge { Held, Pressed, Released }

    static readonly Dictionary<string, (Edge Edge, ScriptedNoelInput Mask)> Inputs = new()
    {
        ["isAtkO"] = (Edge.Held, ScriptedNoelInput.Attack),
        ["isAtkPD"] = (Edge.Pressed, ScriptedNoelInput.Attack),
        ["isAtkU"] = (Edge.Released, ScriptedNoelInput.Attack),
        ["isEvadeO"] = (Edge.Held, ScriptedNoelInput.Evade),
        ["isEvadePD"] = (Edge.Pressed, ScriptedNoelInput.Evade),
        ["isEvadeU"] = (Edge.Released, ScriptedNoelInput.Evade),
        ["isMagicO"] = (Edge.Held, ScriptedNoelInput.Magic),
        ["isMagicStickO"] = (Edge.Held, ScriptedNoelInput.Magic),
        ["isMagicNeutralO"] = (Edge.Held, ScriptedNoelInput.Magic),
        ["isMagicPD"] = (Edge.Pressed, ScriptedNoelInput.Magic),
        ["isMagicStickPD"] = (Edge.Pressed, ScriptedNoelInput.Magic),
        ["isMagicNeutralPD"] = (Edge.Pressed, ScriptedNoelInput.Magic),
        ["isMagicU"] = (Edge.Released, ScriptedNoelInput.Magic),
        ["isActionO"] = (Edge.Held, ScriptedNoelInput.Attack | ScriptedNoelInput.Evade | ScriptedNoelInput.Magic),
        ["isActionPD"] = (Edge.Pressed, ScriptedNoelInput.Attack | ScriptedNoelInput.Evade | ScriptedNoelInput.Magic),
    };

    static readonly HashSet<string> Disabled = new()
    {
        "isArrowPushHard", "isBOThroughLift", "isBP", "isSubmitO", "isSubmitPD", "isTargettingPD", "isTargettingO", "isTargettingU",
        "isCheckO", "isCheckPD", "isCancelO", "isCancelPD", "isCancelU", "isMenuPD", "isRunO",
        "isMagicLO", "isMagicLPD", "isMagicRO", "isMagicRPD", "isMagicTO", "isMagicTPD", "isMagicBO", "isMagicBPD",
    };

    static IEnumerable<MethodBase> TargetMethods() => AccessTools.GetDeclaredMethods(typeof(M2MoverPr))
        .Where(method => method.ReturnType == typeof(bool) && !method.IsStatic && !method.IsVirtual &&
            (Inputs.ContainsKey(method.Name) || Disabled.Contains(method.Name)));

    static bool Prefix(M2MoverPr __instance, MethodBase __originalMethod, ref bool __result)
    {
        if (__instance is not ScriptedNoel noel) return true;
        __result = false;
        if (Inputs.TryGetValue(__originalMethod.Name, out var input))
        {
            ScriptedNoelInput current = input.Edge switch
            {
                Edge.Pressed => noel.PressedInput,
                Edge.Released => noel.ReleasedInput,
                _ => noel.HeldInput,
            };
            __result = (current & input.Mask) != 0;
        }
        return false;
    }
}
