#nullable enable
using System;
using CradleLoader.API;

namespace CradleLoader.AI;

/// <summary>由 <see cref="AIAPI.Npcs"/> 生成的 NPC：在 <see cref="AIActor"/> 之外多了实例 key、显隐和撤除。</summary>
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
    /// <summary>最近一次 <see cref="SetVisible"/> 设的显隐，初始为 <c>true</c>；失效时为 <c>false</c>。</summary>
    public bool IsVisible => IsValid && visible;

    /// <summary>显示或隐藏躯体（开关它下面所有 <c>Renderer</c>）。</summary>
    public void SetVisible(bool visible)
    {
        EnsureUsable();
        setVisible?.Invoke(visible);
        this.visible = visible;
    }

    /// <summary>从地图上撤掉这个 NPC，并从注册表移除，之后它失效。</summary>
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
