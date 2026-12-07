using System;

namespace CradleLoader.Magic.Definitions
{
    /// <summary>
    /// Placed on generated provider types. CradleLoader.Magic scans mod assemblies at startup and calls their <c>BuildDefinition</c>
    /// to get the <see cref="MagicDefinition"/>. Registration must happen before <c>MagicSelector.readBinaryFrom</c>,
    /// so it does not rely on mods calling a register function in Awake.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class MagicDefinitionProviderAttribute : Attribute
    {
        /// <summary>Name of the parameterless static method on the provider type that returns a <see cref="MagicDefinition"/>.</summary>
        public const string FactoryMethodName = "BuildDefinition";
    }
}
