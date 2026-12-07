#nullable enable
using System.Collections.Generic;

namespace CradleLoader.AI.Authoring;

/// <summary>
/// Behavior ids bundled with the loader (.cai files under CradleLoader/AI/Defaults). The editor's SubTree dropdown lists them;
/// AIModule verifies them with CheckBuiltIns at startup, so a new built-in .cai must be added here too.
/// </summary>
public static class CaiBuiltInBehaviors
{
    /// <summary>List of built-in behavior ids; currently only <c>cl.helper_combat</c>.</summary>
    public static IReadOnlyList<string> Ids { get; } = new[] { "cl.helper_combat" };
}
