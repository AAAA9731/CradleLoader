#nullable enable
using System;
using System.Globalization;
using System.Text;
using evt;
using m2d;
using nel;
using XX;

namespace CradleLoader.Map.Scripts
{
    /// <summary>
    /// 地图事件处理器的参数。只在处理器执行期间有效；处理器返回后调用 <see cref="Run"/> 抛 <see cref="InvalidOperationException"/>。
    /// </summary>
    public sealed class MapEventContext
    {
        readonly StringBuilder script = new StringBuilder();
        bool finished;

        internal MapEventContext(string mapKey, MapEventTrigger trigger, string? lpKey, Map2d? map)
        {
            MapKey = mapKey;
            Trigger = trigger;
            LpKey = lpKey;
            Map = map;
        }

        /// <summary>地图 key。</summary>
        public string MapKey { get; }

        /// <summary>触发方式。</summary>
        public MapEventTrigger Trigger { get; }

        /// <summary>触发的标记点 key；<see cref="MapEventTrigger.Enter"/> 时为 null。</summary>
        public string? LpKey { get; }

        /// <summary>当前地图；取不到时为 null。</summary>
        public Map2d? Map { get; }

        /// <summary>
        /// 追加原版事件命令文本。处理器返回后，所有 <see cref="Run"/> 的文本按调用顺序拼成一段，作为一个事件执行。
        /// 处理器抛异常时，已追加的文本不执行。
        /// </summary>
        /// <param name="script">原版事件命令，可以是多行。例如 <c>"MSG mymod_sign_text"</c>。</param>
        /// <exception cref="ArgumentNullException"><paramref name="script"/> 为 null。</exception>
        /// <exception cref="InvalidOperationException">处理器已经返回。</exception>
        public void Run(string script)
        {
            if (script == null) throw new ArgumentNullException(nameof(script));
            if (finished) throw new InvalidOperationException("MapEventContext.Run was called after the handler returned.");
            this.script.Append(script).Append('\n');
        }

        /// <summary>
        /// 读取当前事件变量容器（<c>EV.getVariableContainer()</c>）里的数值。未定义或不是数字时返回 0。
        /// </summary>
        /// <param name="name">变量名，不带 <c>$</c>。</param>
        public int GetVariable(string name)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("Variable name is empty.", nameof(name));
            return X.NmI(EV.getVariableContainer().Get(name), 0);
        }

        /// <summary>写入事件变量，同 <see cref="GetVariable"/> 使用的容器。</summary>
        /// <param name="name">变量名，不带 <c>$</c>。</param>
        /// <param name="value">写入的值。</param>
        public void SetVariable(string name, int value)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("Variable name is empty.", nameof(name));
            EV.getVariableContainer().define(name, value.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// 读取剧情标记（原版 SF，<c>COOK.getSF</c>），和 <c>CLAPI.Game.Progress.GetStoryFlag</c> 是同一张表。key 原样使用，建议带模组前缀，如 <c>MYMOD_door_opened</c>。
        /// </summary>
        public int GetStoryFlag(string key)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Story flag key is empty.", nameof(key));
            return COOK.getSF(key);
        }

        /// <summary>
        /// 写入剧情标记（原版 SF，<c>COOK.setSF</c>），和 <c>CLAPI.Game.Progress.SetStoryFlag</c> 是同一张表。值必须在 0 到 255 之间，超出时抛异常、不写入。
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> 不在 0 到 255 之间。</exception>
        public void SetStoryFlag(string key, int value)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Story flag key is empty.", nameof(key));
            if (value < 0 || value > 255) throw new ArgumentOutOfRangeException(nameof(value), value, "Story flags are stored as bytes; the value must be 0 to 255.");
            COOK.setSF(key, value);
        }

        /// <summary>结束追加，返回拼好的脚本。之后 <see cref="Run"/> 会抛异常。</summary>
        internal string Finish()
        {
            finished = true;
            return script.ToString();
        }
    }
}
