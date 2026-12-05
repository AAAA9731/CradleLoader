using HarmonyLib;
using nel;

namespace CradleLoader.Magic.Game.Patch
{
    /// <summary>
    /// 在 <c>reloadKindDataScript</c> 返回后注入自定义 <c>MKind</c>，此时原字典已填好。
    /// 该方法已加载时直接返回，所以 Postfix 可能重复触发，注入本身是幂等的。
    /// </summary>
    [HarmonyPatch(typeof(MKind), nameof(MKind.reloadKindDataScript))]
    internal static class Patch_MKind_reloadKindDataScript
    {
        [HarmonyPostfix]
        private static void Postfix() => MagicKindInjector.Inject();
    }
}
