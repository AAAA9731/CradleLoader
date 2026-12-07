using System;
using System.Collections.Generic;

namespace CradleLoader.Content
{
    /// <summary>How to handle two content registrations with the same Key.</summary>
    internal enum ContentConflictPolicy
    {
        /// <summary>Throws <see cref="InvalidOperationException"/> on conflict; the caller handles it (usually reports that one entry and skips it).</summary>
        ThrowImmediately,

        /// <summary>Returns <c>false</c> on conflict and keeps the first registration; the caller handles the conflict.</summary>
        KeepFirst,
    }

    /// <summary>
    /// Content catalog keyed by Key that handles "two sources registered the same Key" conflicts.
    /// Re-registering a Key from the same source (same <c>source</c>) overwrites it; only different sources conflict.
    /// </summary>
    internal sealed class ContentCatalog<TKey, TValue>
    {
        readonly Dictionary<TKey, (TValue Value, string Source)> entries;
        readonly ContentConflictPolicy policy;

        public ContentCatalog(IEqualityComparer<TKey> comparer = null, ContentConflictPolicy policy = ContentConflictPolicy.ThrowImmediately)
        {
            entries = new Dictionary<TKey, (TValue, string)>(comparer);
            this.policy = policy;
        }

        /// <summary>A snapshot copy of the catalog's current contents.</summary>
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
        /// Registers a Key. Re-registering from the same source overwrites (returns <c>true</c> and calls <paramref name="onSameSourceOverwrite"/> when it happens);
        /// registering an existing Key from a different source is a conflict, handled by the policy chosen at construction: <see cref="ContentConflictPolicy.ThrowImmediately"/> throws at once,
        /// <see cref="ContentConflictPolicy.KeepFirst"/> returns <c>false</c> and keeps the first registration.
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

        /// <summary>Removes a Key.</summary>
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
    }
}
