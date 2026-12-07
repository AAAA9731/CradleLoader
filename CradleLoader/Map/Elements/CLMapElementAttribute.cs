#nullable enable
using System;

namespace CradleLoader.Map.Elements
{
    /// <summary>
    /// 标在 <see cref="MapElement"/> 的子类上，登记一种自定义原件。
    /// 地图里 key 等于 <see cref="Prefix"/>，或以 <c>Prefix_</c> 开头的标记点，进图时建成这个原件。
    /// 类需要 public 无参构造。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class CLMapElementAttribute : Attribute
    {
        /// <summary>创建一个原件登记特性，指定它认领的标记点 key 前缀。</summary>
        /// <param name="prefix">标记点 key 的前缀，只含字母、数字、下划线，不以 <c>Exit</c> 开头。</param>
        public CLMapElementAttribute(string prefix)
        {
            Prefix = prefix;
        }

        /// <summary>标记点 key 前缀。</summary>
        public string Prefix { get; }

        /// <summary>编辑器原件面板显示名；为空时用类名。</summary>
        public string? DisplayName { get; set; }

        /// <summary>编辑器原件面板的分组；为空时为 <c>Mod</c>。</summary>
        public string? Category { get; set; }

        /// <summary>编辑器原件面板的说明。</summary>
        public string? Description { get; set; }

        /// <summary>编辑器预览用的 .pxls 相对路径，写法同 <c>CLResource</c>。</summary>
        public string? PreviewPxls { get; set; }

        /// <summary><see cref="PreviewPxls"/> 里使用的姿势名。</summary>
        public string? PreviewPose { get; set; }
    }
}
