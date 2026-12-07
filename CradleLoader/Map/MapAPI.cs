using CradleLoader.Map.Internal;
using CradleLoader.Map.Authoring;
using CradleLoader.Map.Scripts;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace CradleLoader.Map
{
    /// <summary>CradleLoader 自定义地图能力的统一入口。</summary>
    public static class MapAPI
    {
        /// <summary>取得当前打开的地图；没有打开的图（标题画面、尚未进游戏等）时返回 <c>null</c>。</summary>
        public static LiveMap Current => MapRuntime.GetCurrent();

        /// <summary>把草稿编译成地图写盘，并通过原版的异步加载切换过去。key 在本局已存在时抛 <see cref="InvalidOperationException"/>。须在主线程、进入游戏世界后调用，进度看返回的 <see cref="MapTransition"/>。</summary>
        public static MapTransition CreateAndEnter(MapDraft draft)
            => MapRuntime.CreateAndEnter(draft);

        /// <summary>解析 .cmap XML 文本，得到可修改的 <see cref="CmapDocument"/>。格式不对时抛 <see cref="CmapFormatException"/>，<paramref name="sourceName"/> 只用在错误信息里。</summary>
        public static CmapDocument ParseCmap(string xml, string sourceName = ".cmap")
            => CmapDocument.Parse(xml, sourceName);

        /// <summary>编译 .cmap 写盘并进入这张图；同 key 再次调用会重新安装后进入。<paramref name="ownerType"/> 所在程序集是这张图的所有者，key 已属于别的程序集或正在加载时抛 <see cref="InvalidOperationException"/>。须在主线程、进入游戏世界后调用。</summary>
        public static MapTransition LoadAndEnterCmap(CmapDocument document, Type ownerType)
            => MapRuntime.LoadAndEnterCmap(document, ownerType, document?.ToXml());

        /// <summary>解析 .cmap XML 文本后按 <see cref="LoadAndEnterCmap(CmapDocument, Type)"/> 进入。XML 不合法时抛 <see cref="CmapFormatException"/>。</summary>
        public static MapTransition LoadAndEnterCmap(string xml, Type ownerType, string sourceName = ".cmap")
        {
            CmapDocument document = CmapDocument.Parse(xml, sourceName);
            return MapRuntime.LoadAndEnterCmap(document, ownerType, xml);
        }

        /// <summary>
        /// 按游戏地图 ID 导出一张完整场景 PNG。若目标不是当前地图，默认先走游戏原生异步转场；
        /// 操作返回后通过 <see cref="MapPngExport.Status"/> 或 <see cref="MapPngExport.Finished"/> 观察结果。
        /// </summary>
        public static MapPngExport ExportMapPng(
            string mapId,
            string outputPath,
            MapPngExportOptions options = null)
            => MapPngExportRuntime.Start(mapId, outputPath, options);

        /// <summary>用 C# 写地图事件（进图、调查标记点、踩进标记点），和 .cmd 并存。代码登记用 <c>Scripts.On</c>，查看全部登记用 <c>Scripts.Bindings</c>；也可以在静态方法上标 <see cref="CLMapEventAttribute"/>。</summary>
        public static class Scripts
        {
            /// <summary>登记一条代码地图事件，返回的对象 <see cref="IDisposable.Dispose"/> 后撤销。须在主线程调用。登记在下次生成该地图的脚本时生效，即下次进图；已进入的地图不变。</summary>
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static IDisposable On(string mapKey, MapEventTrigger trigger, string lpKey, Action<MapEventContext> handler)
                => MapScripts.On(mapKey, trigger, lpKey, handler, Assembly.GetCallingAssembly());

            /// <summary>全部登记（特性和代码），调试用。</summary>
            public static IReadOnlyList<MapEventBinding> Bindings => MapScripts.Bindings;
        }

        /// <summary>
        /// 用 .cmap 替换游戏里的地图（原版地图或已登记的自定义地图）。替换在读地图本体时生效，不改游戏文件。
        /// 所有者取调用方程序集。
        /// </summary>
        public static class Replace
        {
            /// <summary>
            /// 用 <paramref name="document"/> 替换地图 <paramref name="key"/>。文档会在登记时复制，之后的修改不影响规则。
            /// 文档的 <c>Key</c> 与 <paramref name="key"/> 不同时忽略文档的 key 并记一条 Info。须在主线程调用。
            /// 文档不合法时抛 <see cref="CmapFormatException"/>。
            /// </summary>
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static MapReplacement Map(string key, CmapDocument document, int priority = 0)
                => MapReplaceRegistry.Add(key, document, priority, Assembly.GetCallingAssembly());

            /// <summary>解析 <paramref name="cmapXml"/> 后按 <see cref="Map(string, CmapDocument, int)"/> 登记。XML 解析失败时抛 <see cref="CmapFormatException"/>。</summary>
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static MapReplacement Map(string key, string cmapXml, int priority = 0, string sourceName = ".cmap")
            {
                Assembly caller = Assembly.GetCallingAssembly();
                CmapDocument document = CmapDocument.Parse(cmapXml, sourceName);
                return MapReplaceRegistry.Add(key, document, priority, caller);
            }

            /// <summary>全部登记过的规则，按登记顺序，包括被压住的和已释放的。</summary>
            public static IReadOnlyList<MapReplacement> Rules => MapReplaceRegistry.Snapshot();
        }
    }
}
