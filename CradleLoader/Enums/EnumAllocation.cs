using System;

namespace CradleLoader.Enums
{
    /// <summary>
    /// 一个枚举的扩展值怎么分配。同一个枚举类型全局只有一种分配方式，由第一个调用
    /// <see cref="EnumsAPI.For{TEnum}(EnumAllocation)"/> 时给出的决定；之后给出不同的方式会被拒绝。
    /// </summary>
    public sealed class EnumAllocation
    {
        EnumAllocation(long? start, long? max, bool persist, Func<long, bool> isTaken)
        {
            Start = start;
            Max = max;
            Persist = persist;
            IsTaken = isTaken;
        }

        /// <summary>
        /// 紧接在所有已定义值之后递增分配（连 <c>_MAX</c>、<c>_MAXGMC</c> 这类哨兵值也跳过）。
        /// 适合被原版当数组下标、或拿去和 <c>_MAX</c> 比较的枚举；值不持久化，每局按注册顺序重新分配。
        /// </summary>
        public static EnumAllocation AfterDefined()
            => new(null, null, persist: false, null);

        /// <summary>
        /// 从 <paramref name="start"/> 起往上分配，并把"键 → 值"写进 <c>BepInEx/CradleLoader/enums/</c>。
        /// 只往前分配：已分出的值一直归原来的键，新键只拿比记录里所有值都大的数，删掉的模组留下的数也不再分给别人。
        /// 适合数值会写进存档的枚举：重新编号会让存档内容错位。
        /// </summary>
        /// <param name="start">分配起点（含）；可以低于已定义的最大值，已定义的值会被跳过。</param>
        /// <param name="max">能分到的最大值（含）；缺省是底层类型的上限。存档里按更窄的类型存时要设，例如按 ushort 存就是 65535。</param>
        /// <param name="isTaken">额外的占用判定，返回 true 的值不分配；与"原版枚举已定义这个值"叠加。缺省 null 表示不加判定。</param>
        public static EnumAllocation Persistent(long start, long? max = null, Func<long, bool> isTaken = null)
            => new(start, max, persist: true, isTaken);

        /// <summary>最大值（含）；null 表示底层类型的上限。</summary>
        internal long? Max { get; }

        /// <summary>区间起点；null 表示"所有已定义值之后"。</summary>
        internal long? Start { get; }


        /// <summary>是否把分配结果持久化。</summary>
        internal bool Persist { get; }

        /// <summary>
        /// 额外的占用判定，与"原版枚举已定义这个值"叠加：例如原版运行时的表里已经放过这个值（Magic 用它避开 <c>MKind</c> 表里已有的值）。
        /// </summary>
        internal Func<long, bool> IsTaken { get; }

        internal bool SameAs(EnumAllocation other)
            => other != null && Start == other.Start && Max == other.Max && Persist == other.Persist;

        public override string ToString()
            => Start == null ? "after defined values" : $"from {Start} upwards{(Persist ? ", persisted" : "")}";
    }
}
