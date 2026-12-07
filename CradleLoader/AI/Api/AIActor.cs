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
/// A behavior tree instance attached to a vanilla body (an M2Attackable or a vanilla M2EventItem NPC).
/// The tree steps in the host's <c>runPre</c> every frame, scaled by the host's TS; it does not step while paused, in an event, or during a passive reaction.
/// </summary>
public class AIActor
{
    /// <summary>
    /// Time inside the behavior tree is in seconds. The game runs at a fixed 60 fps (<c>Application.targetFrameRate = 60</c>),
    /// so 1 unit of the host's TS is 1 frame = 1/60 s; stepping converts with that.
    /// </summary>
    internal const float SecondsPerStep = 1f / 60f;

    // Holds only overrides (passed to AttachBehavior or set by SetBehaviorParameter), not .cai defaults; hot reload carries only these over, so edited defaults take effect.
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
    /// The body still exists (not destroyed or destructed), its map is not closed, and it has not been detached. When a map closes, <see cref="AIActorRegistry"/> releases the actors on it.
    /// </summary>
    public bool IsValid => !detached && body.IsValid;

    /// <summary>The M2Attackable body; null for vanilla M2EventItem NPCs.</summary>
    public M2Attackable? Character => IsValid ? body.Attackable : null;
    /// <summary>The map the body is on (bound when attached); <c>null</c> when the actor is invalid.</summary>
    public Map2d? Map => IsValid ? body.Map : null;

    /// <summary>The body's faction; see <c>AIAPI.Factions.Of</c> for the rules. neutral when the body is invalid.</summary>
    public string Faction => IsValid ? AiFactions.Of(Mover) : AiFactions.Neutral;

    /// <summary>Map bound at creation, regardless of validity; when a map closes the registry uses it to find the actors to release.</summary>
    internal Map2d? BoundMap => body.Map;
    internal M2Mover Mover => body.Mover;

    /// <summary>X coordinate of the body, the game's <c>M2Mover.x</c>, in map coordinates (tiles); 0 when invalid.</summary>
    public float X => IsValid ? body.X : 0f;
    /// <summary>Y coordinate of the body, the game's <c>M2Mover.y</c>, in map coordinates (tiles); 0 when invalid.</summary>
    public float Y => IsValid ? body.Y : 0f;
    /// <summary>Horizontal velocity, the game's <c>M2Mover.vx</c>, in tiles/frame; 0 when invalid.</summary>
    public float VelocityX => IsValid ? body.VelocityX : 0f;
    /// <summary>Vertical velocity, the game's <c>M2Mover.vy</c>, in tiles/frame; 0 when invalid.</summary>
    public float VelocityY => IsValid ? body.VelocityY : 0f;
    /// <summary>Width of the body's hitbox in tiles: twice the game's half-width <c>M2Mover.sizex</c>; the hitbox is centered on <see cref="X"/>, <see cref="Y"/>.</summary>
    public float Width => IsValid ? body.Width : 0f;
    /// <summary>Height of the body's hitbox in tiles: twice the game's half-height <c>M2Mover.sizey</c>; the hitbox is centered on <see cref="X"/>, <see cref="Y"/>.</summary>
    public float Height => IsValid ? body.Height : 0f;
    /// <summary>The body's current facing (the game's <c>is_right</c>); <see cref="GameFacing.Right"/> when invalid.</summary>
    public GameFacing Facing => (!IsValid || body.IsRight) ? GameFacing.Right : GameFacing.Left;
    /// <summary>Current HP; vanilla NPCs (<c>M2EventItem</c>) have no HP, so 0, same as when invalid.</summary>
    public int Hp => IsValid ? body.Hp : 0;
    /// <summary>Max HP; 0 for vanilla NPCs and when invalid.</summary>
    public int MaxHp => IsValid ? body.MaxHp : 0;
    /// <summary>Current MP; 0 for vanilla NPCs and when invalid.</summary>
    public int Mp => IsValid ? body.Mana : 0;
    /// <summary>Max MP; 0 for vanilla NPCs and when invalid.</summary>
    public int MaxMp => IsValid ? body.MaxMana : 0;

    /// <summary>Vanilla M2EventItem NPCs have no HP and count as alive as long as they exist.</summary>
    public bool IsAlive => IsValid && body.IsAlive;
    /// <summary>The body's key in the game (<c>M2Mover.key</c>); <c>null</c> when invalid.</summary>
    public string? Key => IsValid ? body.Key : null;
    /// <summary>Id of the attached behavior; <c>null</c> when none is attached or the actor is invalid.</summary>
    public string? BehaviorId => IsValid ? behavior?.BehaviorId : null;
    /// <summary>Whether a behavior is attached and enabled.</summary>
    public bool IsBehaviorEnabled => IsValid && behavior != null && behaviorEnabled;
    /// <summary>Current target; <c>null</c> if not set, the target was destroyed, or its map is closed.</summary>
    public M2Attackable? Target => IsValid && IsTargetAlive(target) ? target : null;

    /// <summary>Replacement rule that took over this actor; null for behaviors attached manually with <see cref="AttachBehavior"/>.</summary>
    internal AIReplaceRule? ReplaceRule { get; set; }

    /// <summary>For the debug panel: where the behavior comes from; under a replacement rule, includes the name of the mod that registered it.</summary>
    internal string DebugSource => ReplaceRule == null ? "Manual" : "Replace: " + ReplaceRule.Owner;

    /// <summary>For the debug panel: the runtime of the attached behavior; null when the body is invalid.</summary>
    internal BehaviorRuntime? DebugRuntime => IsValid ? behavior : null;

    /// <summary>For the debug panel: Enemy for vanilla enemies, Custom NPC for other M2Attackable bodies, Vanilla NPC for vanilla M2EventItems.</summary>
    internal string DebugKind => body switch
    {
        AttackableBody attackable => attackable.IsEnemy ? "Enemy" : "Custom NPC",
        EventItemBody => "Vanilla NPC",
        _ => "Unknown",
    };

    /// <summary>For the debug panel: behavior state. The pause reason matches <see cref="GetHostPause"/>; an invalid body counts as having no behavior.</summary>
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

    /// <summary>Moves the body straight to the target coordinates. Sets the position directly, with no pathfinding and no collision fallback.</summary>
    public void Teleport(Vector2 position) { EnsureUsable(); body.SetPosition(position.x, position.y); }

    /// <summary>Moves the body by an offset and returns whether it moved; with <paramref name="checkFoot"/> true it moves with collision, with false it sets the position directly.</summary>
    public bool MoveBy(Vector2 delta, bool checkFoot = true) { EnsureUsable(); return body.MoveBy(delta.x, delta.y, checkFoot); }

    /// <summary>
    /// Sets the movement speed (tiles/frame). Bodies with physics, such as vanilla enemies and the player side, only take the horizontal part: it sets the walk speed the way vanilla walking does, vertical motion comes from gravity and jumps, and <c>y</c> is ignored;
    /// it must be set on every step (as the behavior tree's MoveToTarget does); pass 0 to stop. Bodies without physics get the velocity set directly.
    /// </summary>
    public void SetVelocity(Vector2 velocity) { EnsureUsable(); body.SetVelocity(velocity.x, velocity.y); }

    /// <summary>Sets the facing through the game's <c>setAim</c>.</summary>
    public void SetFacing(GameFacing facing, bool forceSprite = false)
    {
        EnsureUsable();
        body.SetFacing(facing == GameFacing.Right, forceSprite);
    }

    /// <summary>Whether the body's current pose is <paramref name="pose"/> (the game's <c>SpPoseIs</c>); <c>false</c> if invalid or <paramref name="pose"/> is empty.</summary>
    public bool PoseIs(string pose) => IsValid && !string.IsNullOrEmpty(pose) && body.PoseIs(pose);

    /// <summary>Switches the body's pose (the game's <c>SpSetPose</c>).</summary>
    public bool SetPose(string pose)
    {
        EnsureUsable();
        if (string.IsNullOrEmpty(pose)) return false;
        body.SetPose(pose);
        return true;
    }

    /// <summary>Places the body instantly on a named anchor (label point) on the current map; returns false if the anchor does not exist.</summary>
    public bool MoveToAnchor(string anchorKey)
    {
        EnsureUsable();
        return !string.IsNullOrEmpty(anchorKey) && body.MoveToLabel(anchorKey);
    }

    /// <summary>Restores HP (the game's <c>cureHp</c>); does nothing if <paramref name="amount"/> is not greater than 0, and has no effect on vanilla NPCs.</summary>
    public void HealHp(int amount) { EnsureUsable(); if (amount > 0) body.CureHp(amount); }
    /// <summary>Restores MP (the game's <c>cureMp</c>); does nothing if <paramref name="amount"/> is not greater than 0, and has no effect on vanilla NPCs.</summary>
    public void HealMp(int amount) { EnsureUsable(); if (amount > 0) body.CureMp(amount); }
    /// <summary>Overrides the body's faction, same as <c>AIAPI.Factions.Set</c>; works on vanilla NPCs too. Throws if the faction id is not registered.</summary>
    public void SetFaction(string faction) { EnsureUsable(); AiFactions.SetFaction(Mover, faction); }

    /// <summary>Deducts HP directly (the game's <c>applyHpDamage</c>) without the hit flow, and returns the amount actually deducted.</summary>
    public int DamageHp(int amount, bool force = false) { EnsureUsable(); return amount <= 0 ? 0 : body.ApplyHpDamage(amount, force); }
    /// <summary>Deducts MP directly (the game's <c>applyMpDamage</c>) and returns the amount actually deducted.</summary>
    public int DamageMp(int amount, bool force = false) { EnsureUsable(); return amount <= 0 ? 0 : body.ApplyMpDamage(amount, force); }

    /// <summary>
    /// Hits the target with attack parameters. Damage goes through the target's vanilla hit flow (knockback, hit reaction, damage calculation); returns the HP actually deducted.
    /// Calls <c>applyDamage</c> if the target is an <c>NelM2Attacker</c>, otherwise <c>applyHpDamage</c>.
    /// </summary>
    public int HitTarget(M2Attackable target, int damage, float burstVx, float burstVy)
    {
        EnsureUsable();
        if (target == null || damage <= 0 || !IsTargetAlive(target) || !IsHostileTo(target)) return 0;
        return AiHit.Apply(body.Attackable, target, damage, burstVx, burstVy);
    }

    /// <summary>True if hostile to the faction of <paramref name="other"/>. False if the body is invalid or <paramref name="other"/> is null.</summary>
    public bool IsHostileTo(M2Attackable? other) => IsValid && AiFactions.IsHostile(Mover, other);

    /// <summary>
    /// Casts a CradleLoader custom magic (a <c>.cmagic</c> id) immediately, without chanting. The caster must be able to cast: vanilla enemies and .cnpc bodies can,
    /// vanilla NPCs cannot. Returns false if the magic is not registered, the host cannot cast, or it is dead. Aims at <see cref="Target"/>.
    /// </summary>
    public bool CastMagic(string magicId)
    {
        EnsureUsable();
        return CastMagicItem(magicId) != null;
    }

    internal MagicItem? CastMagicItem(string magicId) => IsValid ? AiMagic.Cast(body.Attackable, magicId) : null;

    /// <summary>Attaches and enables behavior <paramref name="behaviorId"/>, replacing the attached one; the behavior tree then takes over movement.</summary>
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

    /// <summary>Detaches the current behavior, clears parameter overrides, and hands movement back to the game; returns <c>false</c> if no behavior is attached.</summary>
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

    /// <summary>Enables or disables the current behavior.</summary>
    public void SetBehaviorEnabled(bool enabled)
    {
        EnsureUsable();
        if (!enabled && behaviorEnabled) behavior?.Abort(AbortReason.NativeStateChanged);
        behaviorEnabled = enabled && behavior != null;
        body.SetMovementControlled(behaviorEnabled);
    }

    /// <summary>Sets the current target; a vanilla enemy's aim target (<c>NAI.AimPr</c>) changes too.</summary>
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

    /// <summary>Clears the current target, along with a vanilla enemy's aim target.</summary>
    public void ClearTarget() { EnsureUsable(); target = null; SyncNativeAim(null); }

    /// <summary>
    /// Reads the current value of a behavior parameter (.cai default plus overrides). Numeric types convert as needed: a .cai number reads as double and an integer as long,
    /// and reading them as <c>int</c> or <c>float</c> also works; other types must match what was stored. Returns false if the parameter is missing or the type does not match.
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

    /// <summary>Overrides one parameter of the current behavior; it stays in effect until the behavior changes and survives hot reload.</summary>
    public bool SetBehaviorParameter<T>(string key, T value)
    {
        EnsureUsable();
        if (behavior == null || string.IsNullOrWhiteSpace(key) || !BehaviorValues.IsSupported(value)) return false;
        if (!behavior.TrySetParameter(key, value)) return false;
        behaviorParameters[key] = value;
        return true;
    }

    /// <summary>
    /// Removes a parameter override from the instance. The parameter reverts to the behavior's declared default; without a declared default it is removed from the behavior and nodes use the node catalog default.
    /// Returns true if an override existed and was removed.
    /// </summary>
    public bool RemoveBehaviorParameter(string key)
    {
        EnsureUsable();
        if (behavior == null || string.IsNullOrEmpty(key) || !behaviorParameters.Remove(key)) return false;
        behavior.TryRemoveParameter(key);
        return true;
    }

    /// <summary>
    /// Postfix of the host's runPre, called only by <see cref="AIStepPatches"/> when the most derived runtime runPre returns,
    /// so stepping happens after the host's state machine for the frame. Re-entry within the same <c>mvRunPre</c> does not step (the pass counter is a safeguard).
    /// Paused when: the map cannot be handled (<c>Map2d.can_handle</c> is false), during a passive reaction, or in an event state; also no step when TS is 0.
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

    /// <summary>Why the host does not step the behavior tree; the enum order is the check order.</summary>
    internal enum HostPause
    {
        None,
        Game,
        HitReaction,
        Event,
    }

    /// <summary>
    /// Whether the host state currently pauses the behavior: in an event, <c>Map2d.can_handle</c> false, or during a passive reaction.
    /// <see cref="StepFromHost"/> and the debug panel's status display share this check.
    /// Events are checked first: in a normal event EV.evInit also makes can_handle false, and checking it first makes the panel show "event".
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
            // Disable first, so if Abort or SetMovementControlled throws, Tick does not continue next frame.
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

    /// <summary>The target object is alive (not destroyed in the Unity sense) and its map is not closed.</summary>
    static bool IsTargetAlive(M2Attackable? candidate) => candidate != null && candidate.Mp != null && !candidate.Mp.closed;

    /// <summary>
    /// A vanilla enemy whose consider is suppressed does not update <c>NAI.AimPr</c>, so setting or clearing the target writes it too; vanilla tickets face and chase based on it.
    /// </summary>
    void SyncNativeAim(M2Attackable? aim)
    {
        if (body.Attackable is NelEnemy enemy && enemy.getAI() is NAI nai) nai.AimPr = aim;
    }

    /// <summary>Throws <see cref="InvalidAIInstanceException"/> if the actor is invalid; every public write operation calls it first.</summary>
    protected void EnsureUsable()
    {
        if (!IsValid) throw new InvalidAIInstanceException(GetType().Name);
    }
}
