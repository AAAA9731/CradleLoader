using HarmonyLib;
using nel;

namespace CradleLoader.Magic.Game.Patch
{
    /// <summary>
    /// 每个 <c>MGContainer</c> 建好后补装自定义 holder。每张地图都会新建一个 <c>MGContainer</c>，
    /// holder 字典也是容器私有的，所以要每张地图都做一次。
    /// </summary>
    [HarmonyPatch(typeof(MGContainer), MethodType.Constructor, new[] { typeof(NelM2DBase) })]
    internal static class Patch_MGContainer_ctor
    {
        [HarmonyPostfix]
        private static void Postfix(MGContainer __instance) => MagicHolderInstaller.Install(__instance);
    }
}
