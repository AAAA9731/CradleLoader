using HarmonyLib;
using nel;

namespace CradleLoader.Magic.Game.Patch
{
    /// <summary>
    /// 原版 <c>MagicItem.kill</c> 的 Postfix，把中间层实例交给取消泵。不挂在 <c>releasePooledObject</c> 上：
    /// 它在多处以不同参数调用，不能当作"魔法结束"的信号。<c>kill</c> 可能被多次调用，所以 <c>OnKilled</c> 必须幂等。
    /// </summary>
    [HarmonyPatch(typeof(MagicItem), nameof(MagicItem.kill))]
    internal static class Patch_MagicItem_kill
    {
        [HarmonyPostfix]
        private static void Postfix(MagicItem __instance) => MagicRuntimeHost.OnKilled(__instance);
    }
}
