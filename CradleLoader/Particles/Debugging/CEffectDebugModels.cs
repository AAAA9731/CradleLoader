using System;
using System.Collections.Generic;
using System.Linq;
using CradleLoader.Particles.Effects;

namespace CradleLoader.Particles.Debugging
{
    /// <summary>One .ceffect on the Particles tab: the source registered by a mod plus its syntax outline.</summary>
    internal sealed class CEffectDebugDocument
    {
        private readonly CEffectOutline _outline;

        internal CEffectDebugDocument(string virtualName, string displayPath, string owner, string text, CEffectOutline outline)
        {
            VirtualName = virtualName;
            DisplayPath = displayPath;
            Owner = owner;
            Text = text;
            _outline = outline;
        }

        internal string VirtualName { get; }

        /// <summary>Embedded resource name, e.g. <c>MyMod.Effects.Sparks.ceffect</c>.</summary>
        internal string DisplayPath { get; }

        /// <summary>Name of the assembly that registered this file.</summary>
        internal string Owner { get; }

        internal string Text { get; }
        internal IReadOnlyList<CEffectSection> Sections => _outline.Sections;
    }

    /// <summary>
    /// Files listed on the Particles tab: the registered catalog of embedded .ceffect files (<see cref="EffectFileRegistry"/>), each with its syntax outline.
    /// The catalog is sealed once at startup; this caches by catalog object and only reparses when the catalog changes.
    /// </summary>
    internal static class CEffectDebugCatalog
    {
        private static IReadOnlyList<EffectFileRecord> _source;
        private static IReadOnlyList<CEffectDebugDocument> _documents = Array.Empty<CEffectDebugDocument>();

        internal static IReadOnlyList<CEffectDebugDocument> Documents
        {
            get
            {
                IReadOnlyList<EffectFileRecord> files = EffectFileRegistry.Instance.Files;
                if (!object.ReferenceEquals(files, _source))
                {
                    // Every text was parsed when sealing, so this does not throw.
                    _documents = files
                        .Select(record => new CEffectDebugDocument(
                            record.VirtualName,
                            record.ResourceName,
                            record.Owner.GetName().Name,
                            record.Text,
                            CEffectSyntax.Parse(record.Text, record.ResourceName)))
                        .ToList()
                        .AsReadOnly();
                    _source = files;
                }

                return _documents;
            }
        }
    }
}
