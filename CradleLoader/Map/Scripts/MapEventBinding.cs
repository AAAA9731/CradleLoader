#nullable enable
using System;

namespace CradleLoader.Map.Scripts
{
    /// <summary>一条已登记的地图事件。由 <see cref="MapAPI.Scripts.On"/> 或 <see cref="CLMapEventAttribute"/> 创建。</summary>
    public sealed class MapEventBinding
    {
        internal MapEventBinding(int id, string mapKey, MapEventTrigger trigger, string? lpKey, string? checkDescription, string owner, Action<MapEventContext> handler)
        {
            Id = id;
            MapKey = mapKey;
            Trigger = trigger;
            LpKey = lpKey;
            CheckDescription = checkDescription;
            Owner = owner;
            Handler = handler;
        }

        /// <summary>登记编号，进程内递增，写进生成的脚本里的 <c>CL_MAP_EVENT</c> 参数。</summary>
        internal int Id { get; }

        /// <summary>地图 key。</summary>
        public string MapKey { get; }

        /// <summary>触发方式。</summary>
        public MapEventTrigger Trigger { get; }

        /// <summary>标记点 key；<see cref="MapEventTrigger.Enter"/> 时为 null。</summary>
        public string? LpKey { get; }

        /// <summary>调查提示文字的 key；为空时为 null。</summary>
        public string? CheckDescription { get; }

        /// <summary>登记者：模组名，取不到时为程序集名。</summary>
        public string Owner { get; }

        /// <summary>处理器被执行的次数。</summary>
        public int HitCount { get; internal set; }

        /// <summary>最近一次的错误：处理器抛出的异常、脚本解析失败，或进图后找不到标记点。没有错误时为 null。</summary>
        public string? LastError { get; internal set; }

        internal Action<MapEventContext> Handler { get; }
    }
}
