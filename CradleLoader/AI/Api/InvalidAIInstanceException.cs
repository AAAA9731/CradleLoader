#nullable enable
using System;

namespace CradleLoader.AI;

/// <summary>对已失效的 <see cref="AIActor"/> 调用写操作时抛出：actor 已被解除、NPC 已撤除，或所在地图已关闭。</summary>
public sealed class InvalidAIInstanceException : InvalidOperationException
{
    internal InvalidAIInstanceException(string what)
        : base($"This AI instance is no longer valid: {what}. It was detached, despawned, or released by a map change.")
    {
    }
}
