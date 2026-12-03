namespace CradleLoader.UI
{
    /// <summary>
    /// <see cref="CUIGraphDefinition"/> 中的一个节点：图内唯一的 <see cref="Key"/> 对应到一个 CUI 名。同一 CuiName 多次出现时 Key 需各自区分（生成器按 "{CuiName}#{序号}" 去重）。
    /// </summary>
    public sealed class CUINodeDefinition
    {
        public string Key { get; }
        public string CuiName { get; }

        public CUINodeDefinition(string key, string cuiName)
        {
            Key = key;
            CuiName = cuiName;
        }
    }
}
