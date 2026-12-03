namespace CradleLoader.Lang
{
    /// <summary>CradleLoader.Lang 的统一入口：解析文档、按当前语言取文案。模组注册文案只走 <c>.plang</c> 生成的代码（<see cref="PlangRuntime.Register"/>）。</summary>
    public static class LangAPI
    {
        public static PlangDocument Load(string path) => PlangDocument.Load(path);

        public static PlangDocument Parse(string xml) => PlangDocument.Parse(xml);

        public static string Get(string key) => PlangRuntime.Get(key);
    }
}
