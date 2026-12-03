#nullable enable
using System;
using System.Collections.Generic;
using CradleLoader.API;
using m2d;
using UnityEngine;

namespace CradleLoader.AI;

public class AIActor
{
    readonly Dictionary<string, object?> behaviorAttributes = new Dictionary<string, object?>(StringComparer.Ordinal);
    M2Attackable? character;
    Map2d? map;
    M2Attackable? target;
    BehaviorRuntime? behavior;
    bool behaviorEnabled;
    bool detached;

    internal AIActor(M2Attackable character, Map2d? map)
    {
        if (character == null) throw new ArgumentNullException(nameof(character));
        this.character = character;
        this.map = map;
    }

    /// <summary>
    /// 角色对象还活着（Unity 意义上未销毁）、所在地图没关闭、也没被解除。原版地图对象重开时复用、角色对象池化，
    /// 所以地图一关闭，挂在它上面的 actor 就由 <see cref="AIActorRegistry"/> 统一释放（见 <c>MapClosed</c>）。
    /// </summary>
    public bool IsValid => !detached && character != null && (map == null || !map.closed);
    public M2Attackable? Character => IsValid ? character : null;
    public Map2d? Map => IsValid ? map : null;

    /// <summary>创建时绑定的地图，不看有效性；地图关闭时注册表据此找出要释放的 actor（那一刻 <see cref="Map"/> 已经是 null）。</summary>
    internal Map2d? BoundMap => map;
    public float X => Character?.x ?? 0f;
    public float Y => Character?.y ?? 0f;
    public float VelocityX => Character?.vx ?? 0f;
    public float VelocityY => Character?.vy ?? 0f;
    public float Width => Character?.getSpWidth() ?? 0f;
    public float Height => Character?.getSpHeight() ?? 0f;
    public GameFacing Facing => (Character?.is_right ?? true) ? GameFacing.Right : GameFacing.Left;
    public int Hp => (int)(Character?.get_hp() ?? 0f);
    public int MaxHp => (int)(Character?.get_maxhp() ?? 0f);
    public int Mp => (int)(Character?.get_mp() ?? 0f);
    public int MaxMp => (int)(Character?.get_maxmp() ?? 0f);
    public bool IsAlive => Character?.is_alive ?? false;
    public string? Key => Character?.key;
    public string? BehaviorId => IsValid ? behavior?.BehaviorId : null;
    public bool IsBehaviorEnabled => IsValid && behavior != null && behaviorEnabled;
    public M2Attackable? Target => IsValid && IsTargetAlive(target) ? target : null;

    /// <summary>把角色直接移动到目标坐标。硬设位置，不做寻路，也不做碰撞回退。</summary>
    public void Teleport(Vector2 position) { EnsureUsable(); character!.setTo(position.x, position.y); }

    /// <summary>按坐标偏移移动角色，返回是否移动成功；<paramref name="checkFoot"/> 为真走带碰撞的位移，为假直接硬设位置。</summary>
    public bool MoveBy(Vector2 delta, bool checkFoot = true)
    {
        EnsureUsable();
        M2Attackable body = character!;
        if (!checkFoot) { body.setTo(body.x + delta.x, body.y + delta.y); return true; }
        return body.moveWithFoot(delta.x, delta.y, null, null, null, false, false);
    }

    public void SetVelocity(Vector2 velocity) { EnsureUsable(); character!.setVelocityForce(velocity.x, velocity.y); }

    /// <summary>走原版 setAim 而非直接写 is_right，避免图像朝向与逻辑朝向脱节。</summary>
    public void SetFacing(GameFacing facing, bool forceSprite = false)
    {
        EnsureUsable();
        character!.setAim(facing == GameFacing.Right ? XX.AIM.R : XX.AIM.L, forceSprite);
    }

    public bool PoseIs(string pose) => IsValid && !string.IsNullOrEmpty(pose) && character!.SpPoseIs(pose);

    public bool SetPose(string pose)
    {
        EnsureUsable();
        if (string.IsNullOrEmpty(pose)) return false;
        character!.SpSetPose(pose);
        return true;
    }

    /// <summary>瞬时放到当前地图的具名锚点（标签点）上；锚点不存在时返回 false。</summary>
    public bool MoveToAnchor(string anchorKey)
    {
        EnsureUsable();
        M2Attackable body = character!;
        if (string.IsNullOrEmpty(anchorKey) || body.Mp?.getLabelPoint(anchorKey) == null) return false;
        body.setToLabelPt(anchorKey);
        return true;
    }

    public void HealHp(int amount) { EnsureUsable(); if (amount > 0) character!.cureHp(amount); }
    public void HealMp(int amount) { EnsureUsable(); if (amount > 0) character!.cureMp(amount); }
    public int DamageHp(int amount, bool force = false) { EnsureUsable(); return amount <= 0 ? 0 : character!.applyHpDamage(amount, force, null); }
    public int DamageMp(int amount, bool force = false) { EnsureUsable(); return amount <= 0 ? 0 : character!.applyMpDamage(amount, force, null); }

    public bool AttachBehavior(string behaviorId, IReadOnlyDictionary<string, object?>? attributes = null)
    {
        EnsureUsable();
        if (string.IsNullOrWhiteSpace(behaviorId)) throw new ArgumentException("Behavior id cannot be empty.", nameof(behaviorId));
        if (!BehaviorRepository.TryCreate(behaviorId, this, attributes, out BehaviorRuntime? next)) return false;
        behavior?.Abort(AbortReason.Replaced);
        behavior = next!;
        behaviorAttributes.Clear();
        foreach (KeyValuePair<string, object?> value in behavior.Attributes) behaviorAttributes[value.Key] = value.Value;
        behaviorEnabled = true;
        return true;
    }

    public bool DetachBehavior()
    {
        EnsureUsable();
        if (behavior == null) return false;
        behavior.Abort(AbortReason.Detached);
        behavior = null;
        behaviorAttributes.Clear();
        behaviorEnabled = false;
        return true;
    }

    public void SetBehaviorEnabled(bool enabled)
    {
        EnsureUsable();
        if (!enabled && behaviorEnabled) behavior?.Abort(AbortReason.NativeStateChanged);
        behaviorEnabled = enabled && behavior != null;
    }

    public bool SetTarget(M2Attackable target)
    {
        EnsureUsable();
        if (!IsTargetAlive(target)) return false;
        AIActor? attachedTarget = AIActorRegistry.Find(target);
        if (attachedTarget != null && !ReferenceEquals(Map, attachedTarget.Map)) return false;
        if (attachedTarget == null && !ReferenceEquals(Map, CLAPI.Game.World.CurrentMap)) return false;
        this.target = target;
        return true;
    }

    public void ClearTarget() { EnsureUsable(); target = null; }

    public bool TryGetBehaviorAttribute<T>(string key, out T value)
    {
        if (IsValid && !string.IsNullOrEmpty(key) && behavior != null &&
            behaviorAttributes.TryGetValue(key, out object? raw) && raw is T typed)
        {
            value = typed;
            return true;
        }
        value = default!;
        return false;
    }

    public bool SetBehaviorAttribute<T>(string key, T value)
    {
        EnsureUsable();
        if (behavior == null || string.IsNullOrWhiteSpace(key) || !BehaviorValues.IsSupported(value)) return false;
        if (!behavior.TrySetAttribute(key, value)) return false;
        behaviorAttributes[key] = value;
        return true;
    }

    public bool RemoveBehaviorAttribute(string key)
    {
        EnsureUsable();
        if (behavior == null || string.IsNullOrEmpty(key) || !behavior.TryRemoveAttribute(key)) return false;
        return behaviorAttributes.Remove(key);
    }

    internal void Tick(float deltaTime)
    {
        if (!IsValid) { Release(AbortReason.CharacterDestroyed); return; }
        if (!IsTargetAlive(target)) target = null;
        if (!behaviorEnabled || behavior == null) return;
        try { behavior.Tick(deltaTime); }
        catch (Exception ex)
        {
            behavior.Abort(AbortReason.NativeStateChanged);
            behaviorEnabled = false;
            CLAPI.Errors.Report(ex, $"CradleLoader.AI behavior '{behavior.BehaviorId}'");
        }
    }

    internal bool ControlsNativeAI => IsBehaviorEnabled;

    internal void ReloadBehavior(string behaviorId)
    {
        if (!IsValid || behavior == null || behavior.BehaviorId != behaviorId) return;
        var attributes = new Dictionary<string, object?>(behaviorAttributes, StringComparer.Ordinal);
        if (!BehaviorRepository.TryCreate(behaviorId, this, attributes, out BehaviorRuntime? next)) return;
        bool wasEnabled = behaviorEnabled;
        behavior.Abort(AbortReason.ConfigReload);
        behavior = next!;
        behaviorEnabled = wasEnabled;
    }

    internal void Release(AbortReason reason)
    {
        if (detached) return;
        behavior?.Abort(reason);
        behavior = null;
        behaviorAttributes.Clear();
        target = null;
        detached = true;
        character = null;
        map = null;
    }

    /// <summary>目标对象还活着（Unity 意义上未销毁）且所在地图没关闭。</summary>
    static bool IsTargetAlive(M2Attackable? candidate) => candidate != null && candidate.Mp != null && !candidate.Mp.closed;

    protected void EnsureUsable()
    {
        if (!IsValid) throw new InvalidAIInstanceException(GetType().Name);
    }
}
