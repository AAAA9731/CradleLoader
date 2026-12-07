#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using CradleLoader.API;
using m2d;
using nel;
using UnityEngine;

namespace CradleLoader.AI;

/// <summary>
/// 挂在一个原版躯体（M2Attackable 或原版 M2EventItem NPC）上的行为树实例。
/// 行为树在宿主每帧的 <c>runPre</c> 里按宿主 TS 步进，暂停、事件、被动反应期间不步进。
/// </summary>
public class AIActor
{
    /// <summary>
    /// 行为树内的时间单位是秒。游戏固定 60fps（<c>Application.targetFrameRate = 60</c>），
    /// 宿主 TS 的 1 单位即 1 帧 = 1/60 秒，步进时按此换算。
    /// </summary>
    internal const float SecondsPerStep = 1f / 60f;

    // 只存覆盖（AttachBehavior 传入的和 SetBehaviorParameter 设的），不含 .cai 默认值；热重载时只把这些带过去，改过的默认值才会生效。
    readonly Dictionary<string, object?> behaviorParameters = new Dictionary<string, object?>(StringComparer.Ordinal);
    readonly IAiBody body;
    M2Attackable? target;
    BehaviorRuntime? behavior;
    bool behaviorEnabled;
    bool detached;
    long lastStepPass = -1;

    internal AIActor(IAiBody body)
    {
        this.body = body ?? throw new ArgumentNullException(nameof(body));
    }

    /// <summary>
    /// 躯体还在（未销毁、未 destruct）、所在地图没关闭、也没被解除。地图关闭时挂在它上面的 actor 由 <see cref="AIActorRegistry"/> 释放。
    /// </summary>
    public bool IsValid => !detached && body.IsValid;

    /// <summary>M2Attackable 躯体；原版 M2EventItem NPC 返回 null。</summary>
    public M2Attackable? Character => IsValid ? body.Attackable : null;
    /// <summary>躯体所在的地图（挂上时绑定）；actor 失效时为 <c>null</c>。</summary>
    public Map2d? Map => IsValid ? body.Map : null;

    /// <summary>躯体的阵营，判定规则见 <c>AIAPI.Factions.Of</c>。躯体失效时为 neutral。</summary>
    public string Faction => IsValid ? AiFactions.Of(Mover) : AiFactions.Neutral;

    /// <summary>创建时绑定的地图，不看有效性；地图关闭时注册表据此找出要释放的 actor。</summary>
    internal Map2d? BoundMap => body.Map;
    internal M2Mover Mover => body.Mover;

    /// <summary>躯体的 x 坐标，即原版 <c>M2Mover.x</c>，地图坐标（单位格）；失效时为 0。</summary>
    public float X => IsValid ? body.X : 0f;
    /// <summary>躯体的 y 坐标，即原版 <c>M2Mover.y</c>，地图坐标（单位格）；失效时为 0。</summary>
    public float Y => IsValid ? body.Y : 0f;
    /// <summary>横向速度，即原版 <c>M2Mover.vx</c>，单位格/帧；失效时为 0。</summary>
    public float VelocityX => IsValid ? body.VelocityX : 0f;
    /// <summary>纵向速度，即原版 <c>M2Mover.vy</c>，单位格/帧；失效时为 0。</summary>
    public float VelocityY => IsValid ? body.VelocityY : 0f;
    /// <summary>躯体碰撞箱的宽，单位格，即原版半宽 <c>M2Mover.sizex</c> 的两倍；碰撞箱以 <see cref="X"/>、<see cref="Y"/> 为中心。</summary>
    public float Width => IsValid ? body.Width : 0f;
    /// <summary>躯体碰撞箱的高，单位格，即原版半高 <c>M2Mover.sizey</c> 的两倍；碰撞箱以 <see cref="X"/>、<see cref="Y"/> 为中心。</summary>
    public float Height => IsValid ? body.Height : 0f;
    /// <summary>躯体当前朝向（原版 <c>is_right</c>）；失效时为 <see cref="GameFacing.Right"/>。</summary>
    public GameFacing Facing => (!IsValid || body.IsRight) ? GameFacing.Right : GameFacing.Left;
    /// <summary>当前体力；原版 NPC（<c>M2EventItem</c>）没有体力，和失效时一样为 0。</summary>
    public int Hp => IsValid ? body.Hp : 0;
    /// <summary>体力上限；原版 NPC 和失效时为 0。</summary>
    public int MaxHp => IsValid ? body.MaxHp : 0;
    /// <summary>当前魔力；原版 NPC 和失效时为 0。</summary>
    public int Mp => IsValid ? body.Mana : 0;
    /// <summary>魔力上限；原版 NPC 和失效时为 0。</summary>
    public int MaxMp => IsValid ? body.MaxMana : 0;

    /// <summary>原版 M2EventItem NPC 没有血量概念，只要存在就视为存活。</summary>
    public bool IsAlive => IsValid && body.IsAlive;
    /// <summary>躯体在原版里的 key（<c>M2Mover.key</c>）；失效时为 <c>null</c>。</summary>
    public string? Key => IsValid ? body.Key : null;
    /// <summary>当前挂着的行为 id；没挂行为或失效时为 <c>null</c>。</summary>
    public string? BehaviorId => IsValid ? behavior?.BehaviorId : null;
    /// <summary>行为是否挂着且启用。</summary>
    public bool IsBehaviorEnabled => IsValid && behavior != null && behaviorEnabled;
    /// <summary>当前目标；没设、目标已销毁或所在地图已关闭时为 <c>null</c>。</summary>
    public M2Attackable? Target => IsValid && IsTargetAlive(target) ? target : null;

    /// <summary>接管本 actor 的替换规则；由手动 <see cref="AttachBehavior"/> 挂上的行为为 null。</summary>
    internal AIReplaceRule? ReplaceRule { get; set; }

    /// <summary>调试面板用：行为来源，替换规则接管时带规则登记者的模组名。</summary>
    internal string DebugSource => ReplaceRule == null ? "Manual" : "Replace: " + ReplaceRule.Owner;

    /// <summary>调试面板用：当前挂着的行为运行时；躯体失效时为 null。</summary>
    internal BehaviorRuntime? DebugRuntime => IsValid ? behavior : null;

    /// <summary>调试面板用：Enemy 为原版敌人，Custom NPC 为其余 M2Attackable 躯体，Vanilla NPC 为原版 M2EventItem。</summary>
    internal string DebugKind => body switch
    {
        AttackableBody attackable => attackable.IsEnemy ? "Enemy" : "Custom NPC",
        EventItemBody => "Vanilla NPC",
        _ => "Unknown",
    };

    /// <summary>调试面板用：行为状态。暂停原因与 <see cref="GetHostPause"/> 一致；躯体失效时视为无行为。</summary>
    internal string DebugState
    {
        get
        {
            if (!IsValid || behavior == null) return "No behavior";
            if (!behaviorEnabled) return "Disabled";
            return GetHostPause() switch
            {
                HostPause.Game => "Paused: game",
                HostPause.HitReaction => "Paused: hit reaction",
                HostPause.Event => "Paused: event",
                _ => "Running",
            };
        }
    }

    /// <summary>把躯体直接移动到目标坐标。硬设位置，不做寻路，也不做碰撞回退。</summary>
    public void Teleport(Vector2 position) { EnsureUsable(); body.SetPosition(position.x, position.y); }

    /// <summary>按坐标偏移移动躯体，返回是否移动成功；<paramref name="checkFoot"/> 为真走带碰撞的位移，为假直接硬设位置。</summary>
    public bool MoveBy(Vector2 delta, bool checkFoot = true) { EnsureUsable(); return body.MoveBy(delta.x, delta.y, checkFoot); }

    /// <summary>
    /// 设定移动速度（格/帧）。原版敌人、玩家侧这类有物理的躯体只认横向：按原版走路的方式设走速，纵向由重力和跳跃决定，<c>y</c> 不生效；
    /// 需要每次步进都设（行为树的 MoveToTarget 就是这样），停下传 0。没有物理的躯体直接设速度。
    /// </summary>
    public void SetVelocity(Vector2 velocity) { EnsureUsable(); body.SetVelocity(velocity.x, velocity.y); }

    /// <summary>设朝向，走原版 <c>setAim</c>。</summary>
    public void SetFacing(GameFacing facing, bool forceSprite = false)
    {
        EnsureUsable();
        body.SetFacing(facing == GameFacing.Right, forceSprite);
    }

    /// <summary>躯体当前姿势是否为 <paramref name="pose"/>（原版 <c>SpPoseIs</c>）；失效或 <paramref name="pose"/> 为空时返回 <c>false</c>。</summary>
    public bool PoseIs(string pose) => IsValid && !string.IsNullOrEmpty(pose) && body.PoseIs(pose);

    /// <summary>切换躯体的姿势（原版 <c>SpSetPose</c>）。</summary>
    public bool SetPose(string pose)
    {
        EnsureUsable();
        if (string.IsNullOrEmpty(pose)) return false;
        body.SetPose(pose);
        return true;
    }

    /// <summary>瞬时放到当前地图的具名锚点（标签点）上；锚点不存在时返回 false。</summary>
    public bool MoveToAnchor(string anchorKey)
    {
        EnsureUsable();
        return !string.IsNullOrEmpty(anchorKey) && body.MoveToLabel(anchorKey);
    }

    /// <summary>恢复体力（原版 <c>cureHp</c>）；<paramref name="amount"/> 不大于 0 时不做事，原版 NPC 上无效果。</summary>
    public void HealHp(int amount) { EnsureUsable(); if (amount > 0) body.CureHp(amount); }
    /// <summary>恢复魔力（原版 <c>cureMp</c>）；<paramref name="amount"/> 不大于 0 时不做事，原版 NPC 上无效果。</summary>
    public void HealMp(int amount) { EnsureUsable(); if (amount > 0) body.CureMp(amount); }
    /// <summary>覆盖躯体的阵营，效果同 <c>AIAPI.Factions.Set</c>，原版 NPC 也适用。阵营 id 未登记时抛出异常。</summary>
    public void SetFaction(string faction) { EnsureUsable(); AiFactions.SetFaction(Mover, faction); }

    /// <summary>直接扣体力（原版 <c>applyHpDamage</c>），不走受击流程，返回实际扣掉的量。</summary>
    public int DamageHp(int amount, bool force = false) { EnsureUsable(); return amount <= 0 ? 0 : body.ApplyHpDamage(amount, force); }
    /// <summary>直接扣魔力（原版 <c>applyMpDamage</c>），返回实际扣掉的量。</summary>
    public int DamageMp(int amount, bool force = false) { EnsureUsable(); return amount <= 0 ? 0 : body.ApplyMpDamage(amount, force); }

    /// <summary>
    /// 用攻击参数打中目标。伤害走目标的原版受击流程（击退、受击反应、伤害计算），返回实际扣掉的 HP。
    /// 目标是 <c>NelM2Attacker</c> 时调 <c>applyDamage</c>，否则调 <c>applyHpDamage</c>。
    /// </summary>
    public int HitTarget(M2Attackable target, int damage, float burstVx, float burstVy)
    {
        EnsureUsable();
        if (target == null || damage <= 0 || !IsTargetAlive(target) || !IsHostileTo(target)) return 0;
        return AiHit.Apply(body.Attackable, target, damage, burstVx, burstVy);
    }

    /// <summary>与 <paramref name="other"/> 的阵营敌对时为真。躯体失效或 <paramref name="other"/> 为 null 时为假。</summary>
    public bool IsHostileTo(M2Attackable? other) => IsValid && AiFactions.IsHostile(Mover, other);

    /// <summary>
    /// 立即放一个 CradleLoader 自定义魔法（<c>.cmagic</c> 的 id），不咏唱。施法者必须能放魔法：原版敌人和 .cnpc 躯体可以，
    /// 原版 NPC 不行。魔法未注册、宿主不能施法或已死亡时返回 false。瞄准取 <see cref="Target"/>。
    /// </summary>
    public bool CastMagic(string magicId)
    {
        EnsureUsable();
        return CastMagicItem(magicId) != null;
    }

    internal MagicItem? CastMagicItem(string magicId) => IsValid ? AiMagic.Cast(body.Attackable, magicId) : null;

    /// <summary>挂上并启用行为 <paramref name="behaviorId"/>，替换已挂的行为，之后由行为树接管移动。</summary>
    public bool AttachBehavior(string behaviorId, IReadOnlyDictionary<string, object?>? parameters = null)
    {
        EnsureUsable();
        if (string.IsNullOrWhiteSpace(behaviorId)) throw new ArgumentException("Behavior id cannot be empty.", nameof(behaviorId));
        if (!BehaviorRepository.TryCreate(behaviorId, this, parameters, out BehaviorRuntime? next)) return false;
        behavior?.Abort(AbortReason.Replaced);
        behavior = next!;
        ReplaceRule = null;
        behaviorParameters.Clear();
        if (parameters != null)
        {
            foreach (KeyValuePair<string, object?> value in parameters) behaviorParameters[value.Key] = value.Value;
        }
        behaviorEnabled = true;
        body.SetMovementControlled(true);
        return true;
    }

    /// <summary>卸下当前行为，参数覆盖一并清掉，移动交还原版；没挂行为时返回 <c>false</c>。</summary>
    public bool DetachBehavior()
    {
        EnsureUsable();
        if (behavior == null) return false;
        behavior.Abort(AbortReason.Detached);
        behavior = null;
        ReplaceRule = null;
        behaviorParameters.Clear();
        behaviorEnabled = false;
        body.SetMovementControlled(false);
        return true;
    }

    /// <summary>启用或停用当前行为。</summary>
    public void SetBehaviorEnabled(bool enabled)
    {
        EnsureUsable();
        if (!enabled && behaviorEnabled) behavior?.Abort(AbortReason.NativeStateChanged);
        behaviorEnabled = enabled && behavior != null;
        body.SetMovementControlled(behaviorEnabled);
    }

    /// <summary>设当前目标；原版敌人的瞄准目标（<c>NAI.AimPr</c>）也同步改。</summary>
    public bool SetTarget(M2Attackable target)
    {
        EnsureUsable();
        if (!IsTargetAlive(target)) return false;
        AIActor? attachedTarget = AIActorRegistry.Find(target);
        if (attachedTarget != null && !ReferenceEquals(Map, attachedTarget.Map)) return false;
        if (attachedTarget == null && !ReferenceEquals(Map, CLAPI.Game.World.CurrentMap)) return false;
        this.target = target;
        SyncNativeAim(target);
        return true;
    }

    /// <summary>清除当前目标，原版敌人的瞄准目标也一并清掉。</summary>
    public void ClearTarget() { EnsureUsable(); target = null; SyncNativeAim(null); }

    /// <summary>
    /// 读行为参数的当前值（.cai 的默认值加上覆盖）。数值类型之间按需换算：.cai 里的 number 读进来是 double、integer 是 long，
    /// 用 <c>int</c>、<c>float</c> 去读也能拿到；其它类型要和存进去的一致。没有这个参数或类型对不上时返回 false。
    /// </summary>
    public bool TryGetBehaviorParameter<T>(string key, out T value)
    {
        value = default!;
        if (!IsValid || string.IsNullOrEmpty(key) || behavior == null || !behavior.Parameters.TryGetValue(key, out object? raw)) return false;
        if (raw is T typed)
        {
            value = typed;
            return true;
        }
        if (raw == null || !IsNumber(raw.GetType()) || !IsNumber(typeof(T))) return false;
        try
        {
            value = (T)Convert.ChangeType(raw, typeof(T), CultureInfo.InvariantCulture);
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    static bool IsNumber(Type type)
        => type == typeof(int) || type == typeof(long) || type == typeof(float) || type == typeof(double)
           || type == typeof(short) || type == typeof(byte) || type == typeof(decimal);

    /// <summary>覆盖当前行为的一个参数，换行为前一直有效，热重载后保留。</summary>
    public bool SetBehaviorParameter<T>(string key, T value)
    {
        EnsureUsable();
        if (behavior == null || string.IsNullOrWhiteSpace(key) || !BehaviorValues.IsSupported(value)) return false;
        if (!behavior.TrySetParameter(key, value)) return false;
        behaviorParameters[key] = value;
        return true;
    }

    /// <summary>
    /// 去掉实例上的参数覆盖。参数恢复为行为声明的默认值；没有声明默认值的，从行为里删掉，节点改用节点目录的默认值。
    /// 有覆盖并已去掉时返回 true。
    /// </summary>
    public bool RemoveBehaviorParameter(string key)
    {
        EnsureUsable();
        if (behavior == null || string.IsNullOrEmpty(key) || !behaviorParameters.Remove(key)) return false;
        behavior.TryRemoveParameter(key);
        return true;
    }

    /// <summary>
    /// 宿主 runPre 后缀调用，只由 <see cref="AIStepPatches"/> 在运行时类型最派生的 runPre 返回时调用，
    /// 所以步进发生在宿主本帧的状态机之后。同一次 <c>mvRunPre</c> 内再次进入时不步进（pass 计数作为保险）。
    /// 暂停条件：地图不可处理（<c>Map2d.can_handle</c> 为假）、被动反应中、事件状态中；TS 为 0 时也不步进。
    /// </summary>
    internal void StepFromHost(long pass)
    {
        if (pass == lastStepPass) return;
        lastStepPass = pass;
        if (!IsValid || !behaviorEnabled || behavior == null) return;
        if (GetHostPause() != HostPause.None) return;
        float ts = body.StepTS;
        if (ts <= 0f) return;
        Step(ts * SecondsPerStep);
    }

    /// <summary>宿主不步进行为树的原因，枚举值顺序即判定顺序。</summary>
    internal enum HostPause
    {
        None,
        Game,
        HitReaction,
        Event,
    }

    /// <summary>
    /// 当前是否因宿主状态暂停：事件中、<c>Map2d.can_handle</c> 为假、被动反应中。
    /// <see cref="StepFromHost"/> 与调试面板的状态显示共用此判定。
    /// 事件先判：普通事件里 EV.evInit 也会让 can_handle 为假，先判它面板才显示"事件"。
    /// </summary>
    internal HostPause GetHostPause()
    {
        if (body.IsInEvent) return HostPause.Event;
        if (!Map2d.can_handle) return HostPause.Game;
        if (body.IsInPassiveReaction) return HostPause.HitReaction;
        return HostPause.None;
    }

    void Step(float seconds)
    {
        if (!IsTargetAlive(target)) target = null;
        BehaviorRuntime running = behavior!;
        try
        {
            running.Tick(seconds);
        }
        catch (Exception ex)
        {
            // 先停用，Abort 或 SetMovementControlled 再抛也不会下一帧接着 Tick。
            behaviorEnabled = false;
            CLAPI.Errors.Report(ex, $"CradleLoader.AI behavior '{running.BehaviorId}'");
            try
            {
                running.Abort(AbortReason.NativeStateChanged);
            }
            catch (Exception abortEx)
            {
                CLAPI.Errors.Report(abortEx, $"CradleLoader.AI abort '{running.BehaviorId}'");
            }
            try
            {
                body.SetMovementControlled(false);
            }
            catch (Exception moveEx)
            {
                CLAPI.Errors.Report(moveEx, $"CradleLoader.AI release movement '{running.BehaviorId}'");
            }
        }
    }

    internal bool ControlsNativeAI => IsBehaviorEnabled;

    internal void ReloadBehavior(string behaviorId)
    {
        if (!IsValid || behavior == null || behavior.BehaviorId != behaviorId) return;
        var parameters = new Dictionary<string, object?>(behaviorParameters, StringComparer.Ordinal);
        if (!BehaviorRepository.TryCreate(behaviorId, this, parameters, out BehaviorRuntime? next)) return;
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
        behaviorParameters.Clear();
        behaviorEnabled = false;
        target = null;
        body.SetMovementControlled(false);
        detached = true;
    }

    /// <summary>目标对象还活着（Unity 意义上未销毁）且所在地图没关闭。</summary>
    static bool IsTargetAlive(M2Attackable? candidate) => candidate != null && candidate.Mp != null && !candidate.Mp.closed;

    /// <summary>
    /// 原版敌人的 consider 被压制后不更新 <c>NAI.AimPr</c>，所以设置或清除目标时同步写入，原版票据据此朝向和追击。
    /// </summary>
    void SyncNativeAim(M2Attackable? aim)
    {
        if (body.Attackable is NelEnemy enemy && enemy.getAI() is NAI nai) nai.AimPr = aim;
    }

    /// <summary>actor 已失效时抛 <see cref="InvalidAIInstanceException"/>；公开的写操作开头都调它。</summary>
    protected void EnsureUsable()
    {
        if (!IsValid) throw new InvalidAIInstanceException(GetType().Name);
    }
}
