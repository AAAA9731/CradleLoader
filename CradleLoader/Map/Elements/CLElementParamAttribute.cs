#nullable enable
using System;

namespace CradleLoader.Map.Elements
{
    /// <summary>
    /// 标在 <see cref="MapElement"/> 子类的公开实例属性上，进图前用标记点说明（META）里同名键的值填入。
    /// 支持 <c>string</c>、<c>int</c>、<c>float</c>、<c>bool</c>、枚举。转换失败时记警告，保留属性原有的值。
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
    public sealed class CLElementParamAttribute : Attribute
    {
        /// <summary>创建一个参数特性，指定要读取的标记点说明键名。</summary>
        /// <param name="key">标记点说明里的键名。</param>
        public CLElementParamAttribute(string key)
        {
            Key = key;
        }

        /// <summary>标记点说明里的键名。</summary>
        public string Key { get; }

        /// <summary>编辑器参数表单里显示的说明。</summary>
        public string? Description { get; set; }
    }
}
