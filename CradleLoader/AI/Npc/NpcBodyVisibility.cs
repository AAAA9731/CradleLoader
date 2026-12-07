#nullable enable
using m2d;
using UnityEngine;

namespace CradleLoader.AI;

/// <summary>
/// Visibility switch for NPC bodies. Native Movers have no common visibility interface, so each <see cref="Renderer"/> in the hierarchy is toggled one by one;
/// several built-in providers used to copy the same implementation, merged into one place here.
/// </summary>
internal static class NpcBodyVisibility
{
    internal static void Set(M2Mover mover, bool visible)
    {
        foreach (Renderer renderer in mover.gameObject.GetComponentsInChildren<Renderer>(true)) renderer.enabled = visible;
    }
}
