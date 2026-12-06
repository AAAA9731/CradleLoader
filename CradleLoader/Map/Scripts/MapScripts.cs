#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace CradleLoader.Map.Scripts
{
    /// <summary>代码登记地图事件，以及查看全部登记。从 <c>MapAPI.Scripts</c> 访问。</summary>
    internal static class MapScripts
    {
        /// <summary>
        /// 登记一条地图事件，返回的对象 <see cref="IDisposable.Dispose"/> 后撤销。须在主线程调用。
        /// 登记在下次生成该地图的脚本时生效，即下次进图；已进入的地图不变，撤销后已生成的脚本里的命令被忽略。
        /// </summary>
        /// <param name="mapKey">地图 key。</param>
        /// <param name="trigger">触发方式。</param>
        /// <param name="lpKey">标记点 key。<see cref="MapEventTrigger.Check"/> 和 <see cref="MapEventTrigger.Stand"/> 必填，<see cref="MapEventTrigger.Enter"/> 不带标记点（传 null 或空串）。</param>
        /// <param name="handler">事件处理器。</param>
        /// <exception cref="ArgumentException">地图 key 为空，或标记点与触发方式不匹配。</exception>
        /// <exception cref="ArgumentNullException"><paramref name="handler"/> 为 null。</exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static IDisposable On(string mapKey, MapEventTrigger trigger, string? lpKey, Action<MapEventContext> handler)
            => On(mapKey, trigger, lpKey, handler, Assembly.GetCallingAssembly());

        /// <summary><see cref="MapAPI.Scripts.On"/> 转到这里时带上它取到的调用方，所有者才是模组而不是 CradleLoader。</summary>
        internal static IDisposable On(string mapKey, MapEventTrigger trigger, string? lpKey, Action<MapEventContext> handler, Assembly caller)
        {
            string owner = Loader.ModulesAPI.ModNameOf(caller) ?? caller.GetName().Name;
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            string? normalizedLp = string.IsNullOrEmpty(lpKey) ? null : lpKey;
            string? error = MapScriptRegistry.Validate(mapKey, trigger, normalizedLp);
            if (error != null) throw new ArgumentException(error);

            MapEventBinding binding = MapScriptRegistry.Add(mapKey, trigger, normalizedLp, null, owner, handler);
            return new Subscription(binding);
        }

        /// <summary>全部登记的地图事件，包括从特性扫描来的。返回的是快照，之后的登记和撤销不影响它。</summary>
        public static IReadOnlyList<MapEventBinding> Bindings => MapScriptRegistry.Snapshot();

        sealed class Subscription : IDisposable
        {
            readonly MapEventBinding binding;
            bool disposed;

            internal Subscription(MapEventBinding binding) => this.binding = binding;

            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                MapScriptRegistry.Remove(binding);
            }
        }
    }
}
