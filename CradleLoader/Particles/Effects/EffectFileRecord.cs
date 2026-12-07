using System.Reflection;

namespace CradleLoader.Particles.Effects
{
    /// <summary>Read-only info about one registered embedded .ceffect resource.</summary>
    public sealed class EffectFileRecord
    {
        internal EffectFileRecord(Assembly owner, string resourceName, string virtualName, string text)
        {
            Owner = owner;
            ResourceName = resourceName;
            VirtualName = virtualName;
            Text = text;
        }

        /// <summary>Assembly that embeds this resource, i.e. the mod that registered it.</summary>
        public Assembly Owner { get; }
        /// <summary>Embedded resource name in the assembly (manifest resource name); automatically scanned ones all end with .ceffect.</summary>
        public string ResourceName { get; }
        /// <summary>Name of the file in the vanilla loader; only letters, digits and underscores.</summary>
        public string VirtualName { get; }
        /// <summary>Character count of the file text, in UTF-16 chars, not bytes.</summary>
        public int CharacterCount => Text.Length;
        internal string Text { get; }
    }
}
