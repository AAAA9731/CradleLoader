#nullable enable
using System;
using System.Reflection;
using evt;
using HarmonyLib;
using m2d;
using nel;
using XX;

namespace CradleLoader.AI;

/// <summary>M2Mover 通用部分。位置、速度、朝向、姿势走 M2Mover 的公开成员，子类只补生命与状态。</summary>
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
    // 原版碰撞箱是以 (x, y) 为中心的半宽 sizex、半高 sizey（mleft = x - sizex 等），单位格；
    // getSpWidth/getSpHeight 在原版里没有类覆写，总是 0，不能用。
    // Size() 在躯体进地图前调用时先存像素，appear 时才除以 CLENM（divide_clen_size），这里一并换算。
    public float Width => HalfToCells(Mover.sizex) * 2f;
    public float Height => HalfToCells(Mover.sizey) * 2f;

    float HalfToCells(float half) => Mover.divide_clen_size ? half / Mover.CLENM : half;
    public bool IsRight => Mover.is_right;
    public float StepTS => Mover.TS;

    public virtual bool IsInPassiveReaction => false;
    /// <summary>有脚本事件在执行（<c>EV.isActive</c>），或本躯体的移动脚本生效中。</summary>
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
    /// 有物理（M2Phys）的躯体每帧由物理重算横向速度，直接写 vx/vy 会被盖掉，所以改走 <c>setWalkXSpeed</c>。
    /// 纵向交给物理（重力、跳跃），<paramref name="vy"/> 不生效；没有物理的躯体直接写速度。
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

    /// <summary>走原版 setAim 而非直接写朝向，避免图像朝向与逻辑朝向脱节。</summary>
    public void SetFacing(bool right, bool forceSprite) => Mover.setAim(right ? XX.AIM.R : XX.AIM.L, forceSprite);

    public bool PoseIs(string pose) => Mover.SpPoseIs(pose);
    public void SetPose(string pose) => Mover.SpSetPose(pose);

    public virtual void SetMovementControlled(bool on) { }
}

/// <summary>M2Attackable 宿主（敌人、城市施法者、自定义 NPC 躯体）。</summary>
internal sealed class AttackableBody : MoverBody
{
    readonly M2Attackable character;

    internal AttackableBody(M2Attackable character, Map2d? map) : base(character, map)
    {
        this.character = character;
    }

    public override M2Attackable? Attackable => character;

    /// <summary>躯体是否为原版敌人（<see cref="NelEnemy"/>）。</summary>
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

    /// <summary>敌人只有 STAND 才是常态；其余状态（受击、眩晕、吸收、死亡、OD 激活、召唤中）都由原版接管。</summary>
    public override bool IsInPassiveReaction
        => !character.is_alive || (character is NelEnemy enemy && !enemy.isNormalState());
}

/// <summary>原版 M2EventItem NPC。没有血量；移动由行为树经 <see cref="AiNpcMovePat"/> 接管。</summary>
internal sealed class EventItemBody : MoverBody
{
    readonly M2EventItem item;
    M2MovePat? nativePattern;
    bool controlled;

    internal EventItemBody(M2EventItem item, Map2d? map) : base(item, map)
    {
        this.item = item;
    }

    // 接管期间被挡下的事件 MovePat 命令（最后一次），停止接管时重放。
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<M2EventItem, BlockedMovePat> blockedPatterns = new();

    /// <summary>被挡下的 MovePat 命令：模式名，以及命令行的副本（pose_prefix 与参数从它读）。通过 <c>setMovePattern(string)</c> 来的没有命令行。</summary>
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

    /// <summary>当前 MovePat 是否为行为树安装的那个。</summary>
    internal static bool IsTakenOver(M2EventItem item) => item.MPat is AiNpcMovePat;

    /// <summary>
    /// 记下被挡下的命令。<paramref name="line"/> 是原版的读取器，会被复用，所以存副本（<see cref="StringHolder"/> 的复制构造）。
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
    /// 直接写 MPat 字段而不走 setMovePattern：后者可能 destruct 原版模式（destructMovePat），还原时就放不回去了。
    /// 原版模式保存在 <see cref="nativePattern"/>，停止接管时放回。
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
        // 接管期间事件要换的模式现在补上；走原版 setMovePattern，它会按需销毁旧模式。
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
