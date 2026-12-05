using System;

namespace CradleLoader.Magic.Definitions
{
    /// <summary>
    /// 加在生成的提供器类型上。CradleLoader.Magic 启动时扫描模组程序集，调用它的 <c>BuildDefinition</c>
    /// 取得 <see cref="MagicDefinition"/>。注册必须早于 <c>MagicSelector.readBinaryFrom</c>，
    /// 所以不靠模组在 Awake 里调用注册函数。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class MagicDefinitionProviderAttribute : Attribute
    {
        /// <summary>提供器类型上无参、返回 <see cref="MagicDefinition"/> 的静态方法名。</summary>
        public const string FactoryMethodName = "BuildDefinition";
    }
}
