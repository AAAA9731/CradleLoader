using System;

namespace CradleLoader.UI
{
    /// <summary>
    /// 标注在 .cuisln 生成的静态图类上（须暴露 <c>public static CUIGraphDefinition Definition</c>）。<see cref="CUIManager.Init"/> 会登记该图并自动创建一份默认共享实例。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class CUISolutionAutoRegistrationAttribute : Attribute
    {
    }
}
