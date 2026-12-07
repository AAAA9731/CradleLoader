#nullable enable
using System;
using CradleLoader.API;

namespace CradleLoader.AI;

/// <summary>An NPC spawned by <see cref="AIAPI.Npcs"/>: an <see cref="AIActor"/> plus an instance key, visibility and despawning.</summary>
public sealed class AINpc : AIActor
{
    readonly Action? despawn;
    readonly Action<bool>? setVisible;
    bool visible = true;

    internal AINpc(IAiBody body, string instanceKey, string? defaultFaction, Action? despawn, Action<bool>? setVisible)
        : base(body)
    {
        InstanceKey = instanceKey;
        DefaultFaction = defaultFaction;
        this.despawn = despawn;
        this.setVisible = setVisible;
    }

    /// <summary>Instance key, unique within its map.</summary>
    public string InstanceKey { get; }
    /// <summary>Default faction given by the provider at spawn; an override (<c>SetFaction</c>) takes precedence.</summary>
    internal string? DefaultFaction { get; }
    /// <summary>Visibility last set by <see cref="SetVisible"/>, initially <c>true</c>; <c>false</c> when invalid.</summary>
    public bool IsVisible => IsValid && visible;

    /// <summary>Shows or hides the body (turns all <c>Renderer</c>s under it on or off).</summary>
    public void SetVisible(bool visible)
    {
        EnsureUsable();
        setVisible?.Invoke(visible);
        this.visible = visible;
    }

    /// <summary>Removes this NPC from the map and from the registry; it is invalid afterwards.</summary>
    public bool Despawn()
    {
        EnsureUsable();
        try
        {
            despawn?.Invoke();
            AIActorRegistry.RemoveNpc(this);
            Release(AbortReason.Despawned);
            return true;
        }
        catch (Exception ex)
        {
            CLAPI.Errors.Report(ex, $"CradleLoader.AI despawn '{InstanceKey}'");
            return false;
        }
    }
}
