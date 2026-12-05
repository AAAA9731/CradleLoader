namespace CradleLoader.Map.Scripts
{
    /// <summary>地图事件的触发方式，对应原版事件类型行 <c>load</c>、<c>check</c>、<c>stand</c>。</summary>
    public enum MapEventTrigger
    {
        /// <summary>每次进图时执行（原版 <c>load</c>）。不需要标记点。</summary>
        Enter,

        /// <summary>按调查键时执行（原版 <c>check</c>）。需要标记点。</summary>
        Check,

        /// <summary>踩进标记点区域时执行（原版 <c>stand</c>）。需要标记点。</summary>
        Stand,
    }
}
