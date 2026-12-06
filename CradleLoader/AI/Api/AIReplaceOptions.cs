#nullable enable
using System.Collections.Generic;

namespace CradleLoader.AI;

/// <summary>替换规则的选项，见 <see cref="AIAPI.Replace"/>。</summary>
public sealed class AIReplaceOptions
{
    /// <summary>传给行为的参数覆盖值，经 <c>AttachBehavior</c> 生效。为 null 时用行为自己的默认值。</summary>
    public IReadOnlyDictionary<string, object?>? Parameters { get; set; }

    /// <summary>同一个对象命中多条规则时，优先级大的胜；相同则后登记的胜。</summary>
    public int Priority { get; set; }

    /// <summary>
    /// 登记时是否对当前地图上已有的对象立即生效。为 false 时只影响之后出现的对象。
    /// </summary>
    public bool ApplyToExisting { get; set; } = true;
}
