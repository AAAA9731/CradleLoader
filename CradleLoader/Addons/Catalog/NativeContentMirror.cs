using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CradleLoader.Addons.Definitions;

namespace CradleLoader.Addons.Catalog
{
    /// <summary>
    /// Read-only mirror of vanilla content. Adapters replace it in whole batches per category, and readers get a published snapshot that does not change afterwards,
    /// so the lock is held only while replacing and taking snapshots; filtering and sorting happen outside the lock.
    /// </summary>
    internal sealed class NativeContentMirror
    {
        private readonly object gate = new object();
        private IReadOnlyDictionary<string, NativeItemDescriptor> items = Empty<NativeItemDescriptor>();
        private IReadOnlyDictionary<string, NativePluginDescriptor> plugins = Empty<NativePluginDescriptor>();
        private IReadOnlyDictionary<string, NativeSkillDescriptor> skills = Empty<NativeSkillDescriptor>();

        internal IReadOnlyDictionary<string, NativeItemDescriptor> Items
        {
            get { lock (gate) { return items; } }
        }

        internal IReadOnlyDictionary<string, NativePluginDescriptor> Plugins
        {
            get { lock (gate) { return plugins; } }
        }

        internal IReadOnlyDictionary<string, NativeSkillDescriptor> Skills
        {
            get { lock (gate) { return skills; } }
        }

        internal void ReplaceItems(IDictionary<string, NativeItemDescriptor> replacement)
        {
            var published = new ReadOnlyDictionary<string, NativeItemDescriptor>(replacement);
            lock (gate)
            {
                items = published;
            }
        }

        internal void ReplacePlugins(IEnumerable<NativePluginDescriptor> descriptors)
        {
            IReadOnlyDictionary<string, NativePluginDescriptor> published = Publish(descriptors, x => x.Id);
            lock (gate)
            {
                plugins = published;
            }
        }

        internal void ReplaceSkills(IEnumerable<NativeSkillDescriptor> descriptors)
        {
            IReadOnlyDictionary<string, NativeSkillDescriptor> published = Publish(descriptors, x => x.Id);
            lock (gate)
            {
                skills = published;
            }
        }

        private static IReadOnlyDictionary<string, TDescriptor> Publish<TDescriptor>(
            IEnumerable<TDescriptor> descriptors,
            Func<TDescriptor, string> idOf) =>
            new ReadOnlyDictionary<string, TDescriptor>(
                (descriptors ?? Array.Empty<TDescriptor>()).ToDictionary(idOf, StringComparer.Ordinal));

        private static IReadOnlyDictionary<string, TDescriptor> Empty<TDescriptor>() =>
            new ReadOnlyDictionary<string, TDescriptor>(
                new Dictionary<string, TDescriptor>(StringComparer.Ordinal));
    }
}
