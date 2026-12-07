#nullable enable
using System.Reflection;
using HarmonyLib;
using m2d;
using XX;

namespace CradleLoader.AI;

/// <summary>
/// Vanilla NPCs taken over by a behavior tree do not accept MovePat commands from event scripts, which would switch them back to a vanilla move pattern.
/// Blocked commands (pattern name, copy of the command line) are recorded and replayed through <c>setMovePattern</c> when the takeover stops.
/// MovePat commands in events may run after the takeover starts and could not be restored without recording them.
/// </summary>
[HarmonyPatch]
internal static class Patch_MovePat_CreateMovePattern
{
    static MethodBase TargetMethod()
        => AccessTools.Method(typeof(M2MovePat), nameof(M2MovePat.createMovePattern),
            new[] { typeof(StringHolder), typeof(string), typeof(M2EventItem), typeof(M2MovePat).MakeByRefType() });

    static bool Prefix(StringHolder? __0, string __1, M2EventItem __2)
    {
        if (!EventItemBody.IsTakenOver(__2)) return true;
        EventItemBody.RememberNativePattern(__2, __1, __0);
        return false;
    }
}
