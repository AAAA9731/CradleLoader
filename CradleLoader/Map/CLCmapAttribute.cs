using System;

namespace CradleLoader.Map
{
    /// <summary>
    /// 标在 VS 生成的 .cmap 类上。类需要有 <c>public static string Xml</c> 属性，返回地图 XML。
    /// 启动时登记，地图 key 取自 XML 里的 key。同一个 key 被两处登记时，先登记的生效，后面的记错误日志。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class CLCmapAttribute : Attribute
    {
    }
}
