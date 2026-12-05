#nullable enable
using System.Reflection;
using HarmonyLib;
using m2d;
using XX;

namespace CradleLoader.AI;

/// <summary>
/// 行为树接管的原版 NPC 不接受事件脚本的 MovePat 命令，否则会被改回原版移动模式。
/// 被挡下的命令（模式名、命令行副本）记下来，停止接管时经 <c>setMovePattern</c> 重放。
/// 事件里的 MovePat 命令可能在接管之后才执行，不记下来就无法补上。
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
