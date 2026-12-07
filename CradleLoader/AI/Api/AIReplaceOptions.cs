#nullable enable
using System.Collections.Generic;

namespace CradleLoader.AI;

/// <summary>Options of a replacement rule; see <see cref="AIAPI.Replace"/>.</summary>
public sealed class AIReplaceOptions
{
    /// <summary>Parameter overrides passed to the behavior, applied through <c>AttachBehavior</c>. If null, the behavior's own defaults are used.</summary>
    public IReadOnlyDictionary<string, object?>? Parameters { get; set; }

    /// <summary>When an object matches several rules, the higher priority wins; on a tie, the one registered later wins.</summary>
    public int Priority { get; set; }

    /// <summary>
    /// Whether the rule applies immediately to objects already on the current map when registered. If false, it only affects objects that appear later.
    /// </summary>
    public bool ApplyToExisting { get; set; } = true;
}
