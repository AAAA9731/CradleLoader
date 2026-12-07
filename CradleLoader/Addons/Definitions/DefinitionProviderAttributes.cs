using System;

namespace CradleLoader.Addons.Definitions
{
    /// <summary>Put on a class to mark it as providing an item definition.</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class ItemDefinitionProviderAttribute : Attribute
    {
        /// <summary>Factory method name: <c>BuildDefinition</c>.</summary>
        public const string FactoryMethodName = "BuildDefinition";
    }

    /// <summary>Put on a class to mark it as providing a plugin definition.</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class PluginDefinitionProviderAttribute : Attribute
    {
        /// <summary>Factory method name: <c>BuildDefinition</c>.</summary>
        public const string FactoryMethodName = "BuildDefinition";
    }

    /// <summary>Put on a class to mark it as providing a skill definition.</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class SkillDefinitionProviderAttribute : Attribute
    {
        /// <summary>Factory method name: <c>BuildDefinition</c>.</summary>
        public const string FactoryMethodName = "BuildDefinition";
    }

    /// <summary>Put on a class to mark it as providing an item overlay behavior.</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class ItemOverlayProviderAttribute : Attribute
    {
        /// <summary>Factory method name: <c>BuildOverlay</c>.</summary>
        public const string FactoryMethodName = "BuildOverlay";
    }
}
