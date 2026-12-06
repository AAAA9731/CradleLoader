using System.Collections.Generic;

namespace CradleLoader.Localization
{
    /// <summary>
    /// 给 <c>.clang</c> 生成的代码用；模组自己写代码用 <c>CLAPI.Localization</c>（<see cref="LocalizationAPI"/>）。
    /// 生成的注册类在 <see cref="ClangRegistryScanner.ScanAll"/> 时调 <see cref="Register"/> 把各 Key 的文案登记进 CradleLoader 的文案表，
    /// 生成的属性调 <see cref="Get"/> 取值。两个方法都只是转调 <c>CLAPI.Localization</c>，查表顺序和登记规则以那边的说明为准。
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public static class ClangRuntime
    {
        /// <summary>
        /// 注册一个 Key 的文案（<paramref name="values"/> 应只含编辑器里启用的语言，语言代码大小写不敏感）。
        /// 行为同 <c>CLAPI.Localization.Register</c>：同一 Key 重复注册时保留先注册的那份、记一行警告。
        /// </summary>
        public static void Register(string key, string neutralValue, IReadOnlyDictionary<string, string> values)
        {
            CLAPI.Localization.Register(key, neutralValue, values);
        }

        /// <summary>
        /// 按游戏当前语言取这个 Key 的文案，原版文本表优先，其次是文案表（同 <c>CLAPI.Localization.Get</c>）。
        /// 两边都没有返回 <c>null</c>（非空串）。
        /// </summary>
        public static string Get(string key)
        {
            return CLAPI.Localization.Get(key);
        }
    }
}
