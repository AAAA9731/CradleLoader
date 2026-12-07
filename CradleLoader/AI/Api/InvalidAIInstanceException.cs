#nullable enable
using System;

namespace CradleLoader.AI;

/// <summary>Thrown when a write operation is called on an invalid <see cref="AIActor"/>: the actor was detached, the NPC was despawned, or its map was closed.</summary>
public sealed class InvalidAIInstanceException : InvalidOperationException
{
    internal InvalidAIInstanceException(string what)
        : base($"This AI instance is no longer valid: {what}. It was detached, despawned, or released by a map change.")
    {
    }
}
