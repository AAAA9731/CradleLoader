using System;

namespace CradleLoader.Addons.Definitions
{
    /// <summary>标在类上，表示这个类提供一件物品定义。</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class ItemDefinitionProviderAttribute : Attribute
    {
        /// <summary>工厂方法名，即 <c>BuildDefinition</c>。</summary>
        public const string FactoryMethodName = "BuildDefinition";
    }

    /// <summary>标在类上，表示这个类提供一个插件定义。</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class PluginDefinitionProviderAttribute : Attribute
    {
        /// <summary>工厂方法名，即 <c>BuildDefinition</c>。</summary>
        public const string FactoryMethodName = "BuildDefinition";
    }

    /// <summary>标在类上，表示这个类提供一个技能定义。</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class SkillDefinitionProviderAttribute : Attribute
    {
        /// <summary>工厂方法名，即 <c>BuildDefinition</c>。</summary>
        public const string FactoryMethodName = "BuildDefinition";
    }

    /// <summary>标在类上，表示这个类提供一个物品覆盖行为。</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class ItemOverlayProviderAttribute : Attribute
    {
        /// <summary>工厂方法名，即 <c>BuildOverlay</c>。</summary>
        public const string FactoryMethodName = "BuildOverlay";
    }
}
