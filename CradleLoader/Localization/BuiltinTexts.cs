namespace CradleLoader.Localization
{
    /// <summary>
    /// CradleLoader 内置文案（核心与各模块）的统一登记点，由 <c>Plugin.Awake</c> 调一次，早于一切 <c>.plang</c>，因此内置文案不会被模组的同名 key 顶掉。
    /// 每张文案表（<c>*Strings</c> 类）写法相同：
    /// <list type="bullet">
    /// <item>常量就是显示用字符串 <c>&amp;&amp;key</c>，key 用 <c>cl_</c> 开头的小写字母、数字、下划线（原版内联 <c>&amp;&amp;key</c> 写法只认这三种字符）；</item>
    /// <item>一个 <c>Register(LocalizationAPI)</c>，用 <see cref="LocalizationAPI.Register(string, string, string, string, string)"/> 写齐英文、简体中文、繁体中文、日文四份；</item>
    /// <item>取值一律 <c>CLAPI.Localization.Text(常量)</c> 现查、不缓存，跟随玩家随时切换的语言。</item>
    /// </list>
    /// </summary>
    internal static class BuiltinTexts
    {
        internal static void RegisterAll()
        {
            LocalizationAPI loc = CLAPI.Localization;

            CLStrings.Register(loc);
            Title.NoticeStrings.Register(loc);
            UI.SearchStrings.Register(loc);
            Loader.ModManagerStrings.Register(loc);
            Res.ResStrings.Register(loc);
            Event.Game.Debugging.PevtDebugStrings.Register(loc);
        }
    }
}
