using System;

namespace CradleLoader.UI
{
    /// <summary>
    /// 标在 <see cref="ICUI"/> 实现上：启动时创建实例，按 <see cref="ICUI.Name"/> 注册成共享实例。需要公开的无参构造函数。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class CUIAutoRegistrationAttribute : Attribute
    {
    }
}
