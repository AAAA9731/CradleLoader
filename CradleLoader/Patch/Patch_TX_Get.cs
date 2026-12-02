using System;
using HarmonyLib;
using XX;

namespace CradleLoader.Patch
{
    /// <summary>
    /// 让通过 <see cref="CLAPI.Localization"/> 注册的本地化 key 能直接从游戏原生 <c>TX.Get</c>
    /// 管线里查到文案：命中 resolver 就写入 <c>__result</c> 并跳过原版，否则放行走原版查表/回退逻辑。
    /// <c>TX.Get</c> 有两个重载，必须显式给出参数类型，否则 <c>PatchAll</c> 会抛 <c>AmbiguousMatchException</c>
    /// 并中断 <c>Plugin.Awake</c>。
    /// </summary>
    [HarmonyPatch(typeof(TX), nameof(TX.Get), new[] { typeof(string), typeof(string) })]
    internal static class Patch_TX_Get
    {
        /// <summary>
        /// 为真时 Prefix 直接放行。<see cref="Localization.LocalizationAPI"/> 自己查原版 <c>TX.Get</c> 前先置位，
        /// 免得同一个 key 被 resolver 再问一遍。
        /// </summary>
        [ThreadStatic]
        internal static bool Bypass;

        static bool Prefix(string title, ref string __result)
        {
            if (Bypass)
            {
                return true;
            }

            string resolved = CLAPI.Localization.Resolve(title);
            if (resolved == null)
            {
                return true;
            }

            __result = resolved;
            return false;
        }
    }
}
