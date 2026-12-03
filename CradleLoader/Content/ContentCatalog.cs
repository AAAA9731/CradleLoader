using System;
using System.Collections.Generic;

namespace CradleLoader.Content
{
    /// <summary>内容注册撞了同一个 Key 时的处置方式。</summary>
    public enum ContentConflictPolicy
    {
        /// <summary>发现冲突立刻抛 <see cref="InvalidOperationException"/>，调用方自行处理（通常是单条报告并跳过这一条）。</summary>
        ThrowImmediately,

        /// <summary>发现冲突返回 <c>false</c>，保留先注册的一方，由调用方处理冲突。</summary>
        KeepFirst,
    }

    /// <summary>
    /// 按 Key 注册的内容目录，处理"两个来源注册了同一个 Key"的冲突。
    /// 同一来源（<c>source</c> 相同）重复注册同一个 Key 是覆盖，不同来源才是冲突。
    /// </summary>
    public sealed class ContentCatalog<TKey, TValue>
    {
        readonly Dictionary<TKey, (TValue Value, string Source)> entries;
        readonly ContentConflictPolicy policy;

        public ContentCatalog(IEqualityComparer<TKey> comparer = null, ContentConflictPolicy policy = ContentConflictPolicy.ThrowImmediately)
        {
            entries = new Dictionary<TKey, (TValue, string)>(comparer);
            this.policy = policy;
        }

        /// <summary>当前目录内容的一份快照拷贝。</summary>
        public IReadOnlyDictionary<TKey, TValue> Snapshot
        {
            get
            {
                var snapshot = new Dictionary<TKey, TValue>(entries.Count, entries.Comparer);
                foreach (KeyValuePair<TKey, (TValue Value, string Source)> entry in entries)
                {
                    snapshot[entry.Key] = entry.Value.Value;
                }

                return snapshot;
            }
        }

        /// <summary>
        /// 注册一个 Key。同一来源重复注册视为覆盖（返回 <c>true</c>，覆盖发生时回调 <paramref name="onSameSourceOverwrite"/>）；
        /// 不同来源注册已存在的 Key 是冲突，按构造时选定的策略处置：<see cref="ContentConflictPolicy.ThrowImmediately"/> 立刻抛出，
        /// <see cref="ContentConflictPolicy.KeepFirst"/> 返回 <c>false</c>，先注册的一方保留。
        /// </summary>
        public bool TryRegister(TKey key, TValue value, string source, Action<string> onSameSourceOverwrite = null)
        {
            if (entries.TryGetValue(key, out (TValue Value, string Source) existing))
            {
                if (string.Equals(existing.Source, source, StringComparison.Ordinal))
                {
                    onSameSourceOverwrite?.Invoke(
                        $"'{key}' was registered more than once by '{source}'; the later registration overrode the earlier one.");
                    entries[key] = (value, source);
                    return true;
                }

                if (policy == ContentConflictPolicy.ThrowImmediately)
                {
                    throw new InvalidOperationException(
                        $"'{key}' from '{source}' conflicts with an existing registration from '{existing.Source}'.");
                }

                return false;
            }

            entries.Add(key, (value, source));
            return true;
        }

        /// <summary>移除一个 Key。</summary>
        public bool Remove(TKey key) => entries.Remove(key);

        public bool TryGet(TKey key, out TValue value)
        {
            if (entries.TryGetValue(key, out (TValue Value, string Source) existing))
            {
                value = existing.Value;
                return true;
            }

            value = default;
            return false;
        }

        public bool ContainsKey(TKey key) => entries.ContainsKey(key);

        /// <summary>清空目录；模块关闭时用来重置静态状态。</summary>
        public void Clear() => entries.Clear();
    }
}
