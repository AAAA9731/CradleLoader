using System;

namespace CradleLoader.Localization
{
    /// <summary>
    /// 标注在某个 <see cref="IClangRegistrar"/> 实现上，参与 <see cref="ClangRegistryScanner.ScanAll"/> 的自动扫描注册。
    /// 被标注的类型须有无参构造函数（可以是非公开的）。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class ClangAutoRegistrationAttribute : Attribute
    {
    }
}
