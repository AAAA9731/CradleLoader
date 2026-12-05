using HarmonyLib;
using nel;

namespace CradleLoader.Magic.Game.Patch
{
    /// <summary>
    /// 读档前再注入一次 MKind。<c>MagicSelector.readBinaryFrom</c> 逐条读 <c>ushort</c> 并调 <c>MKind.Get</c>，
    /// 查不到就静默跳过，玩家已学会的自定义魔法会消失且没有提示。<c>MKind.reloadKindDataScript</c> 的 Postfix
    /// 通常已经注入过，这里是兜底。
    /// </summary>
    [HarmonyPatch(typeof(MagicSelector), nameof(MagicSelector.readBinaryFrom))]
    internal static class Patch_MagicSelector_readBinaryFrom
    {
        [HarmonyPrefix]
        private static void Prefix() => MagicKindInjector.Inject();
    }
}
