#nullable enable
using System;
using m2d;
using nel;
using UnityEngine;

namespace CradleLoader.AI;

/// <summary>Combat inputs a mod can supply to a <see cref="ScriptedNoel"/>.</summary>
[Flags]
public enum ScriptedNoelInput
{
    /// <summary>No input.</summary>
    None = 0,
    /// <summary>Attack input.</summary>
    Attack = 1,
    /// <summary>Evade or shield input.</summary>
    Evade = 2,
    /// <summary>Magic input.</summary>
    Magic = 4,
}

/// <summary>A Noel NPC driven by mod code or an AI behavior. Its body and animations use the game's PRMain.</summary>
public class ScriptedNoel : PRMain
{
    /// <summary>Definition ID for <see cref="AIAPI.Npcs.Spawn(NpcSpawnRequest)"/>.</summary>
    public const string DefinitionId = "noel.scripted";

    /// <summary>Combat actions held during the game's input queries.</summary>
    public ScriptedNoelInput HeldInput { get; set; }

    /// <summary>Combat actions just pressed. Callers supply and clear these pulses on their own simulation ticks.</summary>
    public ScriptedNoelInput PressedInput { get; set; }

    /// <summary>Combat actions just released. Callers supply and clear these pulses on their own simulation ticks.</summary>
    public ScriptedNoelInput ReleasedInput { get; set; }

    static int appearing;
    internal static bool IsAppearing => appearing > 0;

    /// <summary>Creates a scripted Noel subclass on the current map. Configuration runs before the native body and animator initialize. The caller owns its lifetime.</summary>
    public static T Create<T>(Map2d map, string key, Vector2 position, Action<T>? configure = null) where T : ScriptedNoel
    {
        if (map == null) throw new ArgumentNullException(nameof(map));
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("A mover key is required.", nameof(key));
        if (map.closed || !ReferenceEquals(map, CLAPI.Game.World.CurrentMap))
            throw new InvalidOperationException("The target must be the current open map.");

        T body = map.createMover<T>(key, position.x, position.y);
        try
        {
            configure?.Invoke(body);
            body.newGame();
            body.key = key;
            if (body.GetComponent<Rigidbody2D>() == null) body.gameObject.AddComponent<Rigidbody2D>();
            body.gameObject.name = key;
            map.assignMover(body);
            return body;
        }
        catch
        {
            CLAPI.Errors.Guard(body.destruct, $"removing scripted Noel '{key}' after a failed spawn");
            if (body != null) UnityEngine.Object.Destroy(body.gameObject);
            throw;
        }
    }

    public override void newGame()
    {
        hp = maxhp = 150;
        mp = maxmp = 200;
        EpCon ??= new EpManager(this);
        if (VO == null)
        {
            VO = new PrVoiceController(this, MTR.VcNoelSource, snd_key + ".voice");
            BetoMng = new BetobetoManager("noel");
        }
        base.newGame();
        Ser.clear();
        EpCon.newGame();
        EggCon.newGame(false);
        GaugeBrk.reset();
        AbsorbCon = new AbsorbManagerContainer(5, this);
    }

    public override void createAnimator(ref PrAnimator animator)
    {
        M2PxlAnimatorRT nativeAnimator = Mp.M2D.createBasicPxlAnimatorForRenderTicket(
            this, "noel", "stand", false, DRAW_ORDER.PR1);
        if (animator == null)
        {
            SfPose = new AnimationShuffler(this);
            animator = CreateNoelAnimator(nativeAnimator, MTR.PConNoelAnim);
        }
        animator.initS(nativeAnimator);
    }

    /// <summary>Constructs a Noel animator with its equipment movers. Call <c>initS</c> after assigning the animator.</summary>
    protected PrAnimator CreateNoelAnimator(M2PxlAnimatorRT animator, PrPoseContainer poses) =>
        new NpcAnimator(this, animator, poses);

    sealed class NpcAnimator : PrNoelAnimator
    {
        internal NpcAnimator(ScriptedNoel owner, M2PxlAnimatorRT animator, PrPoseContainer poses)
            : base(owner, animator, poses, false)
        {
            if (Hat != null) return;
            Hat = owner.Mp.createMover<M2NoelHat>($"{owner.key}.hat", owner.x, owner.y);
            Hat.do_not_destruct_when_remove = true;
            Hat.initImage(poses.getHatImgArray());
            Hat.gameObject.SetActive(false);
            Hat.gameObject.transform.SetParent(null, false);
        }
    }

    public override void appear(Map2d map)
    {
        appearing++;
        try { base.appear(map); }
        finally { appearing--; }
        UP?.destruct();
        UP = null;
    }

    public override void refineMoveKey(bool ignore_keypushdown = false) => manip = Skill.runPre();
    public override bool isRO(int press = 0, bool ignore_lockmove = false) => false;
    public override bool isLO(int press = 0, bool ignore_lockmove = false) => false;
    public override bool isTO(int press = 0) => false;
    public override bool isBO(int press = 0) => false;
    public override bool isJumpO(int press = 0) => false;
    public override bool isRunO() => false;
    public override bool isRU() => false;
    public override bool isLU() => false;
    public override bool isRU(int holded_alloc, bool kill_flag = true) => false;
    public override bool isLU(int holded_alloc, bool kill_flag = true) => false;
    public override bool isTU() => false;
    public override bool isBU() => false;
    public override bool isJumpU() => false;
    public override bool isRP(int press_max = 1, bool ignore_lockmove = false) => false;
    public override bool isLP(int press_max = 1, bool ignore_lockmove = false) => false;
    public override bool isTP(int press_max = 1) => false;
#if AIC_030_OR_GREATER
    public override bool isBP(int press_max = 1) => false;
    public override bool isTargettingU(int alloc_frame = 1) => false;
#endif
    public override bool isJumpPD(int alloc_frame = 1) => false;
    public override bool isRunningRO(out bool stick_over) => stick_over = false;
    public override bool isRunningLO(out bool stick_over) => stick_over = false;
    public override bool isRunningPD(int alloc_frame = 1) => false;
    public override bool isRunningU(int alloc_frame = 1) => false;
    public override void PadVib(string vib_key, float level = 1f) { }
    public override bool runUi() => false;
    public override HITTYPE getHitType(M2Ray ray) => HITTYPE.EN;
}
