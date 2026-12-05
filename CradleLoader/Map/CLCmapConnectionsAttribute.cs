using System;

namespace CradleLoader.Map
{
    /// <summary>
    /// 标在 VS 生成的 .cmapc 类上，形状同 <see cref="CLCmapAttribute"/>。
    /// 一个程序集只认第一份，其余记错误日志。所有程序集的连接合并成一张图，只用于 <see cref="CLCmapAttribute"/> 登记的地图。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class CLCmapConnectionsAttribute : Attribute
    {
    }
}
