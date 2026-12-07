#nullable enable
using System;
using System.Reflection;
using evt;
using HarmonyLib;
using m2d;
using nel;
using XX;

namespace CradleLoader.AI;

/// <summary>Common M2Mover part. Position, velocity, facing and pose go through M2Mover's public members; subclasses only add life and state.</summary>
internal abstract class MoverBody : IAiBody
{
    readonly Map2d? map;

    protected MoverBody(M2Mover mover, Map2d? map)
    {
        Mover = mover ?? throw new ArgumentNullException(nameof(mover));
        this.map = map;
    }

    public M2Mover Mover { get; }
    public abstract M2Attackable? Attackable { get; }
    public abstract bool IsAlive { get; }
    public abstract int Hp { get; }
    public abstract int MaxHp { get; }
    public abstract int Mana { get; }
    public abstract int MaxMana { get; }
    public abstract void CureHp(int amount);
    public abstract void CureMp(int amount);
    public abstract int ApplyHpDamage(int amount, bool force);
    public abstract int ApplyMpDamage(int amount, bool force);

    public Map2d? Map => map;
    public string? Key => Mover.key;
    public bool IsValid => Mover != null && !Mover.destructed && (map == null || !map.closed);

    public float X => Mover.x;
    public float Y => Mover.y;
    public float VelocityX => Mover.vx;
    public float VelocityY => Mover.vy;
    // The vanilla hitbox is centered on (x, y) with half-width sizex and half-height sizey (mleft = x - sizex etc.), in tiles;
    // getSpWidth/getSpHeight have no overrides in the game and are always 0, so they cannot be used.
    // When Size() is called before the body enters a map it holds pixels, divided by CLENM only at appear (divide_clen_size); both cases are converted here.
    public float Width => HalfToCells(Mover.sizex) * 2f;
    public float Height => HalfToCells(Mover.sizey) * 2f;

    float HalfToCells(float half) => Mover.divide_clen_size ? half / Mover.CLENM : half;
    public bool IsRight => Mover.is_right;
    public float StepTS => Mover.TS;

    public virtual bool IsInPassiveReaction => false;
    /// <summary>A script event is running (<c>EV.isActive</c>), or this body's move script is active.</summary>
    public virtual bool IsInEvent => EV.isActive() || Mover.isMoveScriptActive();

    public void SetPosition(float x, float y) => Mover.setTo(x, y);

    public bool MoveBy(float dx, float dy, bool checkFoot)
    {
        if (!checkFoot)
        {
            Mover.setTo(Mover.x + dx, Mover.y + dy);
            return true;
        }
        return Mover.moveWithFoot(dx, dy, null, null, null, false, false);
    }

    public bool MoveToLabel(string label)
    {
        if (Mover.Mp?.getLabelPoint(label) == null) return false;
        Mover.setToLabelPt(label);
        return true;
    }

    /// <summary>
    /// Bodies with physics (M2Phys) recompute horizontal velocity every frame, overwriting direct writes to vx/vy, so this goes through <c>setWalkXSpeed</c>.
    /// Vertical motion is left to physics (gravity, jumps) and <paramref name="vy"/> is ignored; bodies without physics get the velocity written directly.
    /// </summary>
    public void SetVelocity(float vx, float vy)
    {
        M2Phys? phy = Mover.getPhysic();
        if (phy == null)
        {
            Mover.setVelocityForce(vx, vy);
            return;
        }
        phy.setWalkXSpeed(vx);
    }

    /// <summary>Goes through the game's setAim instead of writing the facing directly, so the sprite facing and logical facing stay in sync.</summary>
    public void SetFacing(bool right, bool forceSprite) => Mover.setAim(right ? XX.AIM.R : XX.AIM.L, forceSprite);

    public bool PoseIs(string pose) => Mover.SpPoseIs(pose);
    public void SetPose(string pose) => Mover.SpSetPose(pose);

    public virtual void SetMovementControlled(bool on) { }
}

/// <summary>M2Attackable hosts (enemies, city casters, custom NPC bodies).</summary>
internal sealed class AttackableBody : MoverBody
{
    readonly M2Attackable character;

    internal AttackableBody(M2Attackable character, Map2d? map) : base(character, map)
    {
        this.character = character;
    }

    public override M2Attackable? Attackable => character;

    /// <summary>Whether the body is a vanilla enemy (<see cref="NelEnemy"/>).</summary>
    internal bool IsEnemy => character is NelEnemy;
    public override bool IsAlive => character.is_alive;
    public override int Hp => (int)character.get_hp();
    public override int MaxHp => (int)character.get_maxhp();
    public override int Mana => (int)character.get_mp();
    public override int MaxMana => (int)character.get_maxmp();
    public override void CureHp(int amount) => character.cureHp(amount);
    public override void CureMp(int amount) => character.cureMp(amount);
    public override int ApplyHpDamage(int amount, bool force) => character.applyHpDamage(amount, force, null);
    public override int ApplyMpDamage(int amount, bool force) => character.applyMpDamage(amount, force, null);

    /// <summary>For enemies only STAND is the normal state; every other state (hit, stun, absorb, death, OD active, summoning) is handled by the game.</summary>
    public override bool IsInPassiveReaction
        => !character.is_alive || (character is NelEnemy enemy && !enemy.isNormalState());
}

/// <summary>Vanilla M2EventItem NPC. Has no HP; movement is taken over by the behavior tree through <see cref="AiNpcMovePat"/>.</summary>
internal sealed class EventItemBody : MoverBody
{
    readonly M2EventItem item;
    M2MovePat? nativePattern;
    bool controlled;

    internal EventItemBody(M2EventItem item, Map2d? map) : base(item, map)
    {
        this.item = item;
    }

    // The (last) event MovePat command blocked during the takeover, replayed when the takeover stops.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<M2EventItem, BlockedMovePat> blockedPatterns = new();

    /// <summary>A blocked MovePat command: pattern name and a copy of the command line (pose_prefix and arguments are read from it). Commands coming through <c>setMovePattern(string)</c> have no command line.</summary>
    sealed class BlockedMovePat
    {
        internal BlockedMovePat(string key, StringHolder? line)
        {
            Key = key;
            Line = line;
        }
        internal string Key { get; }
        internal StringHolder? Line { get; }
    }

    /// <summary>Whether the current MovePat is the one installed by the behavior tree.</summary>
    internal static bool IsTakenOver(M2EventItem item) => item.MPat is AiNpcMovePat;

    /// <summary>
    /// Records a blocked command. <paramref name="line"/> is the game's reader and gets reused, so a copy is stored (the copy constructor of <see cref="StringHolder"/>).
    /// </summary>
    internal static void RememberNativePattern(M2EventItem item, string key, StringHolder? line)
    {
        blockedPatterns.Remove(item);
        if (!string.IsNullOrEmpty(key)) blockedPatterns.Add(item, new BlockedMovePat(key, line == null ? null : new StringHolder(line)));
    }

    public override M2Attackable? Attackable => null;
    public override bool IsAlive => true;
    public override int Hp => 0;
    public override int MaxHp => 0;
    public override int Mana => 0;
    public override int MaxMana => 0;
    public override void CureHp(int amount) { }
    public override void CureMp(int amount) { }
    public override int ApplyHpDamage(int amount, bool force) => 0;
    public override int ApplyMpDamage(int amount, bool force) => 0;

    public override bool IsInEvent => M2EventCommand.Ev0 == item || base.IsInEvent;

    /// <summary>
    /// Writes the MPat field directly instead of going through setMovePattern: that may destruct the vanilla pattern (destructMovePat), which then could not be put back.
    /// The vanilla pattern is kept in <see cref="nativePattern"/> and put back when the takeover stops.
    /// </summary>
    public override void SetMovementControlled(bool on)
    {
        if (on == controlled) return;
        controlled = on;
        if (on)
        {
            nativePattern = item.MPat;
            item.MPat = new AiNpcMovePat(item);
            return;
        }
        if (item.MPat is AiNpcMovePat) item.MPat = nativePattern;
        nativePattern = null;
        // Apply now the pattern an event wanted during the takeover; goes through the game's setMovePattern, which destroys the old pattern as needed.
        if (blockedPatterns.TryGetValue(item, out BlockedMovePat? blocked))
        {
            blockedPatterns.Remove(item);
            if (!item.destructed)
            {
                if (blocked.Line != null) item.setMovePattern(blocked.Line);
                else item.setMovePattern(blocked.Key);
            }
        }
    }
}
