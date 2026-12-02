using System;

namespace CradleLoader.Enums
{
    /// <summary>
    /// 一个枚举的扩展值怎么分配。同一个枚举类型全局只有一种分配方式，由第一个调用
    /// <see cref="EnumsAPI.For{TEnum}(EnumAllocation)"/> 时给出的决定；之后给出不同的方式会被拒绝。
    /// </summary>
    public sealed class EnumAllocation
    {
        EnumAllocation(long? start, long? endExclusive, bool persist, Func<long, bool> isTaken)
        {
            Start = start;
            EndExclusive = endExclusive;
            Persist = persist;
            IsTaken = isTaken;
        }

        /// <summary>
        /// 紧接在所有已定义值之后递增分配（连 <c>_MAX</c>、<c>_MAXGMC</c> 这类哨兵值也跳过）。
        /// 适合被原版当数组下标、或拿去和 <c>_MAX</c> 比较的枚举；值不持久化，每局按注册顺序重新分配。
        /// </summary>
        public static EnumAllocation AfterDefined(Func<long, bool> isTaken = null)
            => new(null, null, persist: false, isTaken);

        /// <summary>
        /// 在 <c>[start, endExclusive)</c> 区间内分配，并把"键 → 值"写进 <c>BepInEx/CradleLoader/enums/</c> 只增不改。
        /// 适合数值会被写进存档的枚举：重新编号会让存档里的内容错位。
        /// </summary>
        public static EnumAllocation Range(long start, long endExclusive, Func<long, bool> isTaken = null)
        {
            if (endExclusive <= start)
            {
                throw new ArgumentException("The range must not be empty.", nameof(endExclusive));
            }

            return new EnumAllocation(start, endExclusive, persist: true, isTaken);
        }

        /// <summary>区间起点；null 表示"所有已定义值之后"。</summary>
        public long? Start { get; }

        /// <summary>区间终点（不含）；null 表示一直到底层类型的上限。</summary>
        public long? EndExclusive { get; }

        /// <summary>是否把分配结果持久化。</summary>
        public bool Persist { get; }

        /// <summary>
        /// 额外的占用判定，与"原版枚举已定义这个值"叠加：例如原版运行时的表里已经放过这个值（Magic 用它避开 <c>MKind</c> 表里已有的值）。
        /// </summary>
        public Func<long, bool> IsTaken { get; }

        internal bool SameAs(EnumAllocation other)
            => other != null && Start == other.Start && EndExclusive == other.EndExclusive && Persist == other.Persist;

        public override string ToString()
            => Start == null ? "after defined values" : $"range [{Start}, {EndExclusive}){(Persist ? ", persisted" : "")}";
    }
}
