#nullable enable
using System;
using CradleLoader.API;

namespace CradleLoader.AI;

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

    /// <summary>实例 key，在所在地图内唯一。</summary>
    public string InstanceKey { get; }
    /// <summary>生成时由提供者给出的默认阵营，覆盖（<c>SetFaction</c>）优先于它。</summary>
    internal string? DefaultFaction { get; }
    public bool IsVisible => IsValid && visible;

    public void SetVisible(bool visible)
    {
        EnsureUsable();
        setVisible?.Invoke(visible);
        this.visible = visible;
    }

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
