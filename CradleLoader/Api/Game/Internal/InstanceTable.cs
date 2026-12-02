using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace CradleLoader.API
{
    /// <summary>
    /// "同一个游戏对象永远给出同一个包装器"的实现，每种实例类型持有一张自己的表。
    /// 键默认按引用相等比较（<c>UnityEngine.Object</c> 的 <c>Equals</c> 把"已销毁"当 null 比，直接当字典键会丢条目）；
    /// 键本身是字符串的表（事件、任务）构造时传入 <see cref="StringComparer.Ordinal"/> 改为按值比较。
    /// <see cref="Sweep"/> 定期批量清理已失效的条目以免堆积。
    /// </summary>
    internal sealed class InstanceTable<TNative, TWrapper>
        where TNative : class
        where TWrapper : GameInstance
    {
        sealed class ReferenceComparer : IEqualityComparer<TNative>
        {
            internal static readonly ReferenceComparer Instance = new();

            public bool Equals(TNative a, TNative b) => ReferenceEquals(a, b);

            public int GetHashCode(TNative obj) => RuntimeHelpers.GetHashCode(obj);
        }

        readonly Dictionary<TNative, TWrapper> table;
        readonly List<TNative> sweepBuffer = new(8);

        // 遍历用的复用快照缓冲；iterating 为真时缓冲正被占用，重入的遍历改用新列表。
        readonly List<TWrapper> iterBuffer = new(8);
        bool iterating;

        /// <param name="comparer">键的比较方式；缺省按引用相等（游戏对象），字符串键传 <see cref="StringComparer.Ordinal"/>。</param>
        internal InstanceTable(IEqualityComparer<TNative> comparer = null)
        {
            table = new Dictionary<TNative, TWrapper>(comparer ?? ReferenceComparer.Instance);
        }

        /// <summary>取（或建立）某个游戏对象的包装器。传 <c>null</c> 得到 <c>null</c>。</summary>
        internal TWrapper Get(TNative native, Func<TNative, TWrapper> factory)
        {
            if (native == null)
            {
                return null;
            }

            if (table.TryGetValue(native, out TWrapper existing))
            {
                if (existing.IsValid)
                {
                    return existing;
                }

                // 池对象换了新住客：旧包装器已失效，重新发一个，不复用（避免旧回调转嫁给新住客）。
                table.Remove(native);
                existing.Invalidate();
            }

            TWrapper created = factory(native);
            table[native] = created;
            return created;
        }

        /// <summary>已经建过包装器就返回它，没建过返回 <c>null</c>（不新建）。</summary>
        internal TWrapper Peek(TNative native)
        {
            if (native == null)
            {
                return null;
            }

            return table.TryGetValue(native, out TWrapper existing) ? existing : null;
        }

        /// <summary>让某个游戏对象的包装器失效并移出表。</summary>
        internal void Invalidate(TNative native)
        {
            if (native == null || !table.TryGetValue(native, out TWrapper wrapper))
            {
                return;
            }

            table.Remove(native);
            wrapper.Invalidate();
        }

        /// <summary>整表失效。地图切换这类"上一批全体作废"的时刻用。</summary>
        internal void InvalidateAll()
        {
            if (table.Count == 0)
            {
                return;
            }

            var wrappers = new List<TWrapper>(table.Values);
            table.Clear();

            foreach (TWrapper wrapper in wrappers)
            {
                wrapper.Invalidate();
            }
        }

        /// <summary>遍历当前仍有效的包装器，用于原版写入后的状态比对；只有被取到过的实例才在表里。</summary>
        internal void Each(Action<TWrapper> visit) => Visit(visit, valid: true);

        /// <summary>遍历表里已失效、但还没被 <see cref="Sweep"/> 清掉的包装器（原生对象已经不在，例如排队中就被丢掉的事件）。</summary>
        internal void EachStale(Action<TWrapper> visit) => Visit(visit, valid: false);

        void Visit(Action<TWrapper> visit, bool valid)
        {
            if (table.Count == 0)
            {
                return;
            }

            // 先复制再遍历：回调可能间接让实例失效并改动这张表。复制进复用的缓冲；遍历中重入时缓冲正被占用，才退回新建列表。
            bool reuse = !iterating;
            List<TWrapper> snapshot = reuse ? iterBuffer : new List<TWrapper>(table.Count);
            snapshot.AddRange(table.Values);

            if (reuse)
            {
                iterating = true;
            }

            try
            {
                foreach (TWrapper wrapper in snapshot)
                {
                    if (wrapper.IsValid == valid)
                    {
                        visit(wrapper);
                    }
                }
            }
            finally
            {
                if (reuse)
                {
                    iterating = false;
                    iterBuffer.Clear();
                }
            }
        }

        /// <summary>
        /// 丢掉原生对象已经不在的条目，并让它们的包装器失效（摘订阅）。只是回收，不发任何事件；
        /// 正常的生命周期都由补丁在发生时显式失效，这里兜底那些没有补丁点的销毁（对象被 Unity 销毁等）。
        /// </summary>
        internal void Sweep()
        {
            if (table.Count == 0)
            {
                return;
            }

            sweepBuffer.Clear();
            foreach (KeyValuePair<TNative, TWrapper> pair in table)
            {
                if (!pair.Value.IsValid)
                {
                    sweepBuffer.Add(pair.Key);
                }
            }

            foreach (TNative key in sweepBuffer)
            {
                TWrapper wrapper = table[key];
                table.Remove(key);
                wrapper.Invalidate();
            }

            sweepBuffer.Clear();
        }
    }
}
