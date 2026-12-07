using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using CradleLoader.Addons.Authoring;

namespace CradleLoader.Addons.Runtime
{
    /// <summary>Operation type of a modifier.</summary>
    public enum ModifierOperation
    {
        /// <summary>Adds <c>Value</c>.</summary>
        Add,
        /// <summary>Multiplies by <c>Value</c>.</summary>
        Multiply,
        /// <summary>Replaces with <c>Value</c>.</summary>
        Override,
    }

    /// <summary>A single stat modifier, read-only after construction.</summary>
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

        /// <summary>Id of the registrant.</summary>
        public string SourceId { get; }
        /// <summary>Id of the modified stat (Addons id format).</summary>
        public string StatId { get; }
        /// <summary>Operation type of the modifier; see <see cref="ModifierOperation"/>.</summary>
        public ModifierOperation Operation { get; }
        /// <summary>The modifier's value.</summary>
        public double Value { get; }
        /// <summary>Sort key; within one operation type lower applies first, ties are ordered by <see cref="SourceId"/>.</summary>
        public int Priority { get; }
    }

    /// <summary>Registry of stat modifiers.</summary>
    public interface IModifierSink
    {
        /// <summary>Registers a modifier; disposing the returned object removes it.</summary>
        IDisposable Contribute(
            string sourceId,
            string statId,
            ModifierOperation operation,
            double value,
            int priority = 0);

        /// <summary>Computes the modified value of <paramref name="statId"/>: all Add first, then Multiply, then Override, regardless of registration order.</summary>
        double Evaluate(string statId, double baseValue);

        /// <summary>Gets all modifiers of <paramref name="statId"/>, sorted by priority, sourceId and operation type.</summary>
        IReadOnlyList<ModifierContribution> GetContributions(string statId);

        /// <summary>Removes all modifiers registered by <paramref name="sourceId"/>.</summary>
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
        /// Evaluation order is always Add → Multiply → Override, regardless of registration order. Within one operation modifiers are applied in priority, SourceId order,
        /// so the last one in sort order wins for Override.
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
