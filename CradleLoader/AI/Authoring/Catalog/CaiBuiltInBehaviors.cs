#nullable enable
using System.Collections.Generic;

namespace CradleLoader.AI.Authoring;

/// <summary>
/// 加载器自带的行为 id（CradleLoader/AI/Defaults 下的 .cai）。编辑器的 SubTree 下拉列它们；
/// AIModule 启动时用 CheckBuiltIns 核对，加了新的内置 .cai 要同步加到这里。
/// </summary>
public static class CaiBuiltInBehaviors
{
    /// <summary>内置行为 id 列表，目前只有 <c>cl.helper_combat</c>。</summary>
    public static IReadOnlyList<string> Ids { get; } = new[] { "cl.helper_combat" };
}
