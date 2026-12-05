#nullable enable
using System;

namespace CradleLoader.Map.Scripts
{
    /// <summary>
    /// 标在模组的 <c>public static</c> 方法上，签名为 <c>void Name(MapEventContext e)</c>，启动时登记为地图事件。
    /// 同一方法可以标多次。签名不对、地图 key 为空、标记点与触发方式不匹配的，记错误日志并跳过。
    /// </summary>
    /// <example>
    /// <code>
    /// [CLMapEvent("forest_a", MapEventTrigger.Check, "Sign_notice", CheckDescription = "EV_sign_read")]
    /// public static void ReadSign(MapEventContext e)
    /// {
    ///     e.Run("MSG mymod_sign_text");
    /// }
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
    public sealed class CLMapEventAttribute : Attribute
    {
        /// <summary>登记一条地图事件。<paramref name="lpKey"/> 对 <see cref="MapEventTrigger.Enter"/> 必须为空，对 Check 和 Stand 必填。</summary>
        /// <param name="mapKey">地图 key，即 <c>m2d/&lt;key&gt;.cmd</c> 与 <c>.tmap</c> 的文件名（不含扩展名）。</param>
        /// <param name="trigger">触发方式。</param>
        /// <param name="lpKey">标记点 key，可写成 <c>层名..key</c>。</param>
        public CLMapEventAttribute(string mapKey, MapEventTrigger trigger, string? lpKey = null)
        {
            MapKey = mapKey;
            Trigger = trigger;
            LpKey = lpKey;
        }

        /// <summary>地图 key。</summary>
        public string MapKey { get; }

        /// <summary>触发方式。</summary>
        public MapEventTrigger Trigger { get; }

        /// <summary>标记点 key；<see cref="MapEventTrigger.Enter"/> 时为 null。</summary>
        public string? LpKey { get; }

        /// <summary>调查提示文字的 key（原版 <c>%CHECK_DESC</c>）。只对 <see cref="MapEventTrigger.Check"/> 有效，为空时不写。</summary>
        public string? CheckDescription { get; set; }
    }
}
