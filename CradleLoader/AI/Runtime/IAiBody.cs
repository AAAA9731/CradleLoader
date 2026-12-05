#nullable enable
using m2d;

namespace CradleLoader.AI;

/// <summary>
/// 行为树驱动的躯体。树只经由这里读写位置、速度、朝向、姿势和状态。
/// 实现：<see cref="AttackableBody"/>（M2Attackable：敌人、城市施法者、自定义 NPC 躯体）、
/// <see cref="EventItemBody"/>（原版 M2EventItem NPC）。
/// </summary>
internal interface IAiBody
{
    /// <summary>宿主 mover。失效后仍返回原引用，访问前先看 <see cref="IsValid"/>。</summary>
    M2Mover Mover { get; }

    /// <summary>M2Attackable 宿主；原版 M2EventItem 返回 null。</summary>
    M2Attackable? Attackable { get; }

    /// <summary>宿主未销毁、未 destruct，且所在地图未关闭。</summary>
    bool IsValid { get; }

    string? Key { get; }

    /// <summary>绑定时的地图，不随有效性变化；地图关闭时注册表据此释放。</summary>
    Map2d? Map { get; }

    float X { get; }
    float Y { get; }
    float VelocityX { get; }
    float VelocityY { get; }
    float Width { get; }
    float Height { get; }
    bool IsRight { get; }
    bool IsAlive { get; }
    int Hp { get; }
    int MaxHp { get; }
    int Mana { get; }
    int MaxMana { get; }

    /// <summary>步进量 <c>Map2d.TS * baseTS</c>，游戏帧单位：60fps 下 1 即 1/60 秒。</summary>
    float StepTS { get; }

    /// <summary>被动反应中（受击、眩晕、吸收、死亡、换阶段等）。这些由原版处理，树暂停。</summary>
    bool IsInPassiveReaction { get; }

    /// <summary>事件状态：有脚本事件在执行，或自己在对话、移动脚本中。树暂停。</summary>
    bool IsInEvent { get; }

    void SetPosition(float x, float y);
    bool MoveBy(float dx, float dy, bool checkFoot);
    bool MoveToLabel(string label);
    void SetVelocity(float vx, float vy);
    void SetFacing(bool right, bool forceSprite);
    bool PoseIs(string pose);
    void SetPose(string pose);

    void CureHp(int amount);
    void CureMp(int amount);
    int ApplyHpDamage(int amount, bool force);
    int ApplyMpDamage(int amount, bool force);

    /// <summary>行为树开始或停止接管移动。原版 M2EventItem 在此替换或还原 MovePat。</summary>
    void SetMovementControlled(bool on);
}
