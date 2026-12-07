using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using CradleLoader.Addons.Authoring;

namespace CradleLoader.Addons.Runtime
{
    /// <summary>修正的操作类型。</summary>
    public enum ModifierOperation
    {
        /// <summary>加上 <c>Value</c>。</summary>
        Add,
        /// <summary>乘以 <c>Value</c>。</summary>
        Multiply,
        /// <summary>替换为 <c>Value</c>。</summary>
        Override,
    }

    /// <summary>一条数值修正，构造后只读。</summary>
    public sealed class ModifierContribution
    {
        internal ModifierContribution(
            string sourceId,
            string statId,
            ModifierOperation operation,
            double value,
            int priority)
        {
            SourceId = sourceId;
            StatId = statId;
            Operation = operation;
            Value = value;
            Priority = priority;
        }

        /// <summary>登记者的 id。</summary>
        public string SourceId { get; }
        /// <summary>被修正的属性 id（Addons id 格式）。</summary>
        public string StatId { get; }
        /// <summary>修正的操作类型，见 <see cref="ModifierOperation"/>。</summary>
        public ModifierOperation Operation { get; }
        /// <summary>修正的数值。</summary>
        public double Value { get; }
        /// <summary>排序键，同一操作类型内小的先应用；相同时按 <see cref="SourceId"/> 排。</summary>
        public int Priority { get; }
    }

    /// <summary>数值修正的登记表。</summary>
    public interface IModifierSink
    {
        /// <summary>登记一条修正，返回的对象 Dispose 时撤掉这一条。</summary>
        IDisposable Contribute(
            string sourceId,
            string statId,
            ModifierOperation operation,
            double value,
            int priority = 0);

        /// <summary>算出 <paramref name="statId"/> 修正后的值：先应用全部 Add，再 Multiply，最后 Override，与登记顺序无关。</summary>
        double Evaluate(string statId, double baseValue);

        /// <summary>取 <paramref name="statId"/> 的全部修正，按 priority、sourceId、操作类型排序。</summary>
        IReadOnlyList<ModifierContribution> GetContributions(string statId);

        /// <summary>撤掉 <paramref name="sourceId"/> 登记的全部修正。</summary>
        void RemoveSource(string sourceId);
    }

    internal sealed class ModifierEngine : IModifierSink
    {
        private readonly object gate = new object();
        private readonly Dictionary<long, ModifierContribution> contributions =
            new Dictionary<long, ModifierContribution>();
        private long nextId;

        public IDisposable Contribute(
            string sourceId,
            string statId,
            ModifierOperation operation,
            double value,
            int priority = 0)
        {
            ValidateId(sourceId, nameof(sourceId));
            ValidateId(statId, nameof(statId));
            long id;
            lock (gate)
            {
                id = ++nextId;
                contributions.Add(id, new ModifierContribution(sourceId, statId, operation, value, priority));
            }

            return new Removal(this, id);
        }

        /// <summary>
        /// 求值顺序固定为 Add → Multiply → Override，与注册顺序无关。同一操作内按 priority、SourceId 排序后依次应用，
        /// 所以 Override 以排序最后的一个为准。
        /// </summary>
        public double Evaluate(string statId, double baseValue)
        {
            ModifierContribution[] snapshot = Snapshot(statId);
            double result = baseValue;
            foreach (ModifierContribution contribution in snapshot.Where(x => x.Operation == ModifierOperation.Add))
            {
                result += contribution.Value;
            }
            foreach (ModifierContribution contribution in snapshot.Where(x => x.Operation == ModifierOperation.Multiply))
            {
                result *= contribution.Value;
            }
            foreach (ModifierContribution contribution in snapshot.Where(x => x.Operation == ModifierOperation.Override))
            {
                result = contribution.Value;
            }
            return result;
        }

        public IReadOnlyList<ModifierContribution> GetContributions(string statId) => Snapshot(statId);

        public void RemoveSource(string sourceId)
        {
            if (sourceId == null)
            {
                return;
            }

            lock (gate)
            {
                foreach (long id in contributions
                    .Where(x => string.Equals(x.Value.SourceId, sourceId, StringComparison.Ordinal))
                    .Select(x => x.Key)
                    .ToArray())
                {
                    contributions.Remove(id);
                }
            }
        }

        private ModifierContribution[] Snapshot(string statId)
        {
            ValidateId(statId, nameof(statId));
            lock (gate)
            {
                return contributions.Values
                    .Where(x => string.Equals(x.StatId, statId, StringComparison.Ordinal))
                    .OrderBy(x => x.Priority)
                    .ThenBy(x => x.SourceId, StringComparer.Ordinal)
                    .ThenBy(x => x.Operation)
                    .ToArray();
            }
        }

        private void Remove(long id)
        {
            lock (gate)
            {
                contributions.Remove(id);
            }
        }

        private static void ValidateId(string value, string parameter)
        {
            if (!AddonIdentifier.IsValidId(value))
            {
                throw new ArgumentException("Invalid Addons id '" + value + "'.", parameter);
            }
        }

        private sealed class Removal : IDisposable
        {
            private ModifierEngine owner;
            private readonly long id;

            internal Removal(ModifierEngine owner, long id)
            {
                this.owner = owner;
                this.id = id;
            }

            public void Dispose()
            {
                ModifierEngine current = Interlocked.Exchange(ref owner, null);
                current?.Remove(id);
            }
        }
    }
}
