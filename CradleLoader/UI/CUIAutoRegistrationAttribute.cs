using System;

namespace CradleLoader.UI
{
    /// <summary>
    /// 标在 <see cref="ICUI"/> 实现上：按 <see cref="ICUI.Name"/> 注册成共享实例。需要公开的无参构造函数。
    /// 生成代码传 .cui 的文件名：启动时只登记名字，第一次按名字取（Get、Show、菜单入口）时才创建实例和视图模型，
    /// 那时模组的设置、游戏资源都好了。不传文件名（手写的类）时启动时就创建。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class CUIAutoRegistrationAttribute : Attribute
    {
        /// <summary>手写的 <see cref="ICUI"/> 用：启动时就创建实例并按 <see cref="ICUI.Name"/> 注册。</summary>
        public CUIAutoRegistrationAttribute()
        {
        }

        /// <summary>生成代码用：启动时只登记名字，第一次按名字取时才创建实例。</summary>
        /// <param name="fileName">.cui 的文件名（不带扩展名），名字是"模组 Id/文件名"。</param>
        public CUIAutoRegistrationAttribute(string fileName)
        {
            FileName = fileName;
        }

        /// <summary>.cui 的文件名；为 null 时启动时就创建实例。</summary>
        public string FileName { get; }
    }
}
