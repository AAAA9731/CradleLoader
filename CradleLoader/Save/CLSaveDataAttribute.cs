using System;

namespace CradleLoader.Save
{
    /// <summary>
    /// 标记一个随游戏存档保存的模组数据类。CradleLoader 在所有插件加载完后扫描并登记，用 <see cref="SaveAPI.Get{T}"/> 取这一局的实例。
    /// </summary>
    /// <remarks>
    /// 要求：非抽象、非泛型的 class，有 public 无参构造函数；构造出来的对象就是新游戏的初始值。
    /// 用游戏自带的 Newtonsoft.Json（引用游戏 Managed 下的 Newtonsoft.Json.dll）存 public 字段和可读写的 public 属性；只读字段、只读属性不存。
    /// <c>[JsonIgnore]</c> 排除成员，<c>[JsonProperty]</c> 加入非 public 成员。
    /// 读档时存档里没有的成员保持构造出来的值，存档里多出来的成员忽略；集合成员整个换成存档里的，不和构造出来的合并。
    /// Unity 的 <c>Vector2</c>、<c>Vector3</c>、<c>Vector2Int</c>、<c>Vector3Int</c>、<c>Color</c> 可以直接存，其它 Unity 结构体要自己写转换器，用 <c>[JsonConverter]</c> 标在成员上。
    /// </remarks>
    /// <example>
    /// <code>
    /// [CLSaveData("mymod/main", Version = 1)]
    /// public class MyData
    /// {
    ///     public int Kills;
    ///     public List&lt;int&gt; Unlocked = new();
    /// }
    ///
    /// CLAPI.Save.Get&lt;MyData&gt;().Kills++;
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class CLSaveDataAttribute : Attribute
    {
        /// <summary>把类标记为存档数据，分区 ID 是 <paramref name="id"/>。</summary>
        /// <param name="id">分区 ID，在所有模组里唯一，发布后不要改。ASCII 字母、数字和 <c>. - _ /</c>，最长 128 字节，不能以 <c>/</c> 开头或结尾、不能含 <c>//</c>；建议写成 <c>模组Id/名字</c>。</param>
        public CLSaveDataAttribute(string id) => Id = id;

        /// <summary>分区 ID，存档里按它找回这份数据；规则见构造函数。</summary>
        public string Id { get; }

        /// <summary>数据格式版本，1 到 65535。改了成员含义就加一，读档时用 <see cref="ICLSaveDataLoaded.OnLoaded"/> 迁移；存档里的版本比它大时，这份数据恢复成初始值。</summary>
        public int Version { get; set; } = 1;
    }
}
