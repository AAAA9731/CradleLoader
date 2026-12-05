using System;
using System.Collections.Generic;
using CradleLoader.Map.Authoring;

namespace CradleLoader.Map.Debugging
{
    internal sealed class MapDebugSnapshot
    {
        internal string CurrentKey;
        internal string Activity;
        internal DateTime CapturedAt;
        internal IReadOnlyList<MapDebugEntry> Maps;
        internal IReadOnlyList<MapDebugRegistration> Registrations;
        /// <summary>连接图的有向路线，每条 "地图/标记点 -&gt; 地图/标记点"。</summary>
        internal IReadOnlyList<string> Routes;
        internal IReadOnlyList<string> SkippedLinks;
        internal IReadOnlyList<MapDebugReplacement> Replacements;
        /// <summary>[CLMapElement] 登记的原件种类，每条 "前缀  显示名  (模组)"。</summary>
        internal IReadOnlyList<string> ElementKinds;
        /// <summary>当前地图里的自定义原件，每条 "层/key  类名  玩家在内"。</summary>
        internal IReadOnlyList<string> LiveElements;
        /// <summary>C# 地图事件（[CLMapEvent] 和 MapAPI.Scripts.On），每条一行，含命中次数和最后错误。</summary>
        internal IReadOnlyList<string> ScriptBindings;
    }

    /// <summary>[MapAPI.Replace] 登记的一条替换规则。State 为 Active、Shadowed（被同 key 的规则压住）或 Disposed。</summary>
    internal sealed class MapDebugReplacement
    {
        internal string Key;
        internal string Owner;
        internal int Priority;
        internal string State;
        internal bool ReplacesScript;
        internal string LastError;
    }

    /// <summary>[CLCmap] 登记的一张图。Installed 表示本世界已经安装。</summary>
    internal sealed class MapDebugRegistration
    {
        internal string Key;
        internal string Owner;
        internal bool Installed;
    }

    internal sealed class MapDebugEntry
    {
        internal string Key;
        internal string Owner;
        internal string Xml;
        internal CmapDocument Document;
        internal bool IsCurrent;
        internal bool IsLoading;
    }
}
