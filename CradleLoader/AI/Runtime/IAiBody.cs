#nullable enable
using m2d;

namespace CradleLoader.AI;

/// <summary>
/// A body driven by a behavior tree. The tree reads and writes position, velocity, facing, pose and state only through this.
/// Implementations: <see cref="AttackableBody"/> (M2Attackable: enemies, city casters, custom NPC bodies),
/// <see cref="EventItemBody"/> (vanilla M2EventItem NPCs).
/// </summary>
internal interface IAiBody
{
    /// <summary>Host mover. Still returns the original reference after becoming invalid; check <see cref="IsValid"/> before use.</summary>
    M2Mover Mover { get; }

    /// <summary>The M2Attackable host; null for vanilla M2EventItems.</summary>
    M2Attackable? Attackable { get; }

    /// <summary>The host is not destroyed or destructed, and its map is not closed.</summary>
    bool IsValid { get; }

    string? Key { get; }

    /// <summary>Map at binding time, independent of validity; the registry uses it to release on map close.</summary>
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

    /// <summary>Step amount <c>Map2d.TS * baseTS</c>, in game frames: at 60 fps, 1 is 1/60 s.</summary>
    float StepTS { get; }

    /// <summary>In a passive reaction (hit, stun, absorb, death, phase change, etc.). The game handles these and the tree pauses.</summary>
    bool IsInPassiveReaction { get; }

    /// <summary>Event state: a script event is running, or the body itself is in dialogue or a move script. The tree pauses.</summary>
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

    /// <summary>The behavior tree starts or stops controlling movement. Vanilla M2EventItems replace or restore MovePat here.</summary>
    void SetMovementControlled(bool on);
}
