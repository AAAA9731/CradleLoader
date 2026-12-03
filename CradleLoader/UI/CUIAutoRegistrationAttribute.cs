using System;

namespace CradleLoader.UI
{
    /// <summary>
    /// 标注在 <see cref="ICUI"/> 实现上以参与自动注册：<see cref="CUIManager.Init"/> 会创建实例并按 <see cref="ICUI.Name"/> 注册为共享实例。要求有公开无参构造函数。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class CUIAutoRegistrationAttribute : Attribute
    {
    }
}
