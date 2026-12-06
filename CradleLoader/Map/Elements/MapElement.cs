#nullable enable
using System;
using CradleLoader.Res.Pxls;
using m2d;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.Map.Elements
{
    /// <summary>
    /// 自定义地图原件的基类。地图里 key 匹配 <see cref="CLMapElementAttribute"/> 前缀的标记点，进图时建成这个类的实例。
    /// 所有回调在游戏主线程调用；单个回调抛出的异常由框架记录，不影响其它原件。
    /// </summary>
    public abstract class MapElement
    {
        private MapElementLp? owner;
        private readonly MapElementAppearance look = new MapElementAppearance();

        /// <summary>标记点 key。</summary>
        public string Key => owner?.key ?? "";

        /// <summary>所在图层名。</summary>
        public string LayerName => owner?.Lay?.name ?? "";

        /// <summary>所在地图。</summary>
        public Map2d? Map => owner?.Mp;

        /// <summary>左上角，单位为地图格（同标记点的 mapx）。</summary>
        public float X => owner?.mapx ?? 0f;

        /// <summary>左上角，单位为地图格（同标记点的 mapy）。</summary>
        public float Y => owner?.mapy ?? 0f;

        /// <summary>宽，单位为地图格（同标记点的 mapw）。</summary>
        public float Width => owner?.mapw ?? 0f;

        /// <summary>高，单位为地图格（同标记点的 maph）。</summary>
        public float Height => owner?.maph ?? 0f;

        /// <summary>焦点，单位为地图格（同标记点的 mapfocx）。</summary>
        public float FocusX => owner?.mapfocx ?? 0f;

        /// <summary>焦点，单位为地图格（同标记点的 mapfocy）。</summary>
        public float FocusY => owner?.mapfocy ?? 0f;

        /// <summary>玩家的碰撞框与原件的矩形相交时为 true。</summary>
        public bool IsPlayerInside => owner?.IsPlayerInside() ?? false;

        /// <summary>
        /// 标记点说明（META）里 <paramref name="key"/> 的第一个值；没有这个键时为 <c>null</c>。
        /// </summary>
        public string? Param(string key)
        {
            string[] values = ParamValues(key);
            return values.Length > 0 ? values[0] : null;
        }

        /// <summary>标记点说明里 <paramref name="key"/> 的全部值；没有这个键时为空数组。</summary>
        public string[] ParamValues(string key) => owner?.ParamValues(key) ?? Array.Empty<string>();

        /// <summary>
        /// 显示 <paramref name="pose"/> 姿势的动画。资源未就绪时等就绪后再显示；切换到不同的资源或姿势时从第 0 帧开始。
        /// </summary>
        /// <param name="pxls">模组的 PXLS 句柄。</param>
        /// <param name="pose">姿势名。</param>
        /// <param name="loop">为 false 时播完停在最后一帧。</param>
        protected void SetAppearance(PxlsCharacterHandle pxls, string pose, bool loop = true)
        {
            look.Set(pxls, pose, loop);
        }

        /// <summary>切换到同一资源里的另一个姿势。没有调用过 <see cref="SetAppearance"/> 时无效果。</summary>
        protected void PlayPose(string pose, bool loop = true)
        {
            look.Play(pose, loop);
        }

        /// <summary>非循环姿势是否已播完。</summary>
        public bool IsPoseFinished => look.IsFinished;

        /// <summary>停止显示。</summary>
        protected void ClearAppearance()
        {
            look.Clear();
        }

        /// <summary>外观的偏移，单位为像素。</summary>
        protected Vector2 AppearanceOffset
        {
            get => look.Offset;
            set => look.Offset = value;
        }

        /// <summary>为 true 时外观左右镜像。</summary>
        protected bool Flip
        {
            get => look.Flip;
            set => look.Flip = value;
        }

        /// <summary>
        /// 读取剧情标记（原版 SF，和 <c>CLAPI.Game.Progress.GetStoryFlag</c> 是同一张表）。键自动加前缀 <c>CLE_&lt;Prefix&gt;_&lt;地图key&gt;_&lt;标记点key&gt;_</c>，<paramref name="name"/> 接在后面。
        /// </summary>
        /// <returns>0..255，没设过时为 0。</returns>
        protected int GetStoryFlag(string name) => COOK.getSF(FlagKey(name));

        /// <summary>
        /// 写剧情标记（原版 SF，和 <c>CLAPI.Game.Progress.SetStoryFlag</c> 是同一张表）。键自动加上面的前缀。值必须在 0..255 之间，超出时抛异常、不写入。
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> 不在 0..255 之间。</exception>
        protected void SetStoryFlag(string name, int value)
        {
            string key = FlagKey(name);
            if (value < 0 || value > 255) throw new ArgumentOutOfRangeException(nameof(value), value, "Story flags are stored as bytes; the value must be 0 to 255.");
            COOK.setSF(key, value);
        }

        /// <summary>进图时调用。<see cref="CLElementParamAttribute"/> 属性已填好。</summary>
        protected virtual void OnEnter() { }

        /// <summary>
        /// 地图活动时每帧调用。<paramref name="ts"/> 与 <c>Map2d.TS</c> 同单位，1 为 1/60 秒。
        /// </summary>
        protected virtual void OnUpdate(float ts) { }

        /// <summary>离图时调用。只有 <see cref="OnEnter"/> 调用过之后才会调用。</summary>
        protected virtual void OnLeave() { }

        /// <summary>玩家的碰撞框与原件矩形开始相交时调用。进图时已在矩形里，下一帧就会调用。</summary>
        protected virtual void OnPlayerEnter() { }

        /// <summary>玩家的碰撞框离开原件矩形时调用。离图时不调用。</summary>
        protected virtual void OnPlayerExit() { }

        /// <summary>为 true 时建立调查事件（玩家对原件按调查键）。</summary>
        protected virtual bool Checkable => false;

        /// <summary>
        /// 调查提示文字。按原版 <c>check_desc_name</c> 解析：TX 键优先，找不到时按原文显示；为 <c>null</c> 时用默认提示。
        /// 进图后 <see cref="OnEnter"/> 之后取值。
        /// </summary>
        protected virtual string? CheckDescription => null;

        /// <summary>玩家在原件上调查时调用，在原版事件里执行。</summary>
        protected virtual void OnCheck() { }

        /// <summary>脚本或谜题开启原件时调用（原版 <c>activate()</c>）。</summary>
        protected virtual void OnActivate() { }

        /// <summary>脚本或谜题关闭原件时调用（原版 <c>deactivate()</c>）。</summary>
        protected virtual void OnDeactivate() { }

        /// <summary>
        /// 在原版事件里执行一段脚本（原版事件命令文本，每行一条）。脚本作为新事件插到事件队列最前面，当前事件结束后执行。
        /// </summary>
        protected void Run(string script)
        {
            if (script == null) throw new ArgumentNullException(nameof(script));
            if (owner == null) throw new InvalidOperationException("The element is not on a map.");
            owner.RunScript(script);
        }

        internal void Attach(MapElementLp lp)
        {
            owner = lp;
        }

        internal MapElementAppearance Look => look;

        internal void InvokeEnter() => OnEnter();

        internal void InvokeUpdate(float ts) => OnUpdate(ts);

        internal void InvokeLeave() => OnLeave();

        internal void InvokePlayerEnter() => OnPlayerEnter();

        internal void InvokePlayerExit() => OnPlayerExit();

        internal bool InvokeCheckable() => Checkable;

        internal string? InvokeCheckDescription() => CheckDescription;

        internal void InvokeCheck() => OnCheck();

        internal void InvokeActivate() => OnActivate();

        internal void InvokeDeactivate() => OnDeactivate();

        private string FlagKey(string name)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("Flag name cannot be empty.", nameof(name));
            if (owner == null || owner.Mp == null) throw new InvalidOperationException("The element is not on a map.");
            return "CLE_" + owner.Prefix + "_" + owner.Mp.key + "_" + Key + "_" + name;
        }
    }
}
