#nullable enable
using System;
using m2d;
using CradleLoader.AI.Registration;
using UnityEngine;
using CradleLoader.Res.Pxls;
using nel;
using XX;

namespace CradleLoader.AI;

internal sealed class CnpcNpcProvider : INpcBodyProvider
{
    public bool CanSpawn(string definitionId) => CnpcRegistry.TryGet(definitionId, out _);

    public NpcSpawnResult? Spawn(NpcSpawnRequest request, Vector2 position)
    {
        if (!CnpcRegistry.TryGet(request.DefinitionId, out CnpcSubmission submission)) return null;
        PxlsCharacterHandle handle = submission.Resource();
        if (handle == null) throw new InvalidOperationException($".cnpc '{request.DefinitionId}' PXLS resource has not been bound by CradleLoader.Res yet.");
        if (handle.IsFaulted) throw new InvalidOperationException($".cnpc '{request.DefinitionId}' PXLS resource failed to load: {handle.Error?.Message}");
        if (!handle.IsReady || handle.Character == null)
            throw new InvalidOperationException($".cnpc '{request.DefinitionId}' PXLS resource is still loading.");

        Map2d? map = M2DBase.Instance?.curMap;
        if (map == null) return null;
        string key = request.InstanceKey ?? request.DefinitionId;
        CnpcDefinition definition = submission.Definition;
        CLCnpcBody body = map.createMover<CLCnpcBody>(key, position.x, position.y);
        try
        {
            body.Configure(definition);
            body.appear(map);
            map.assignMover(body);
            body.BindCharacter(handle.Title, definition.InitialPose);
            return new NpcSpawnResult(body, body.destruct,
                visible => body.SetVisible(visible), definition.DefaultBehavior, definition.Faction);
        }
        catch
        {
            body.destruct();
            throw;
        }
    }
}

/// <summary>The .cnpc body. The magic-casting part is in <see cref="CLCasterBody"/>.</summary>
internal sealed class CLCnpcBody : CLCasterBody
{
    M2PxlAnimatorRT? animator;
    CnpcHitType hitType;

    internal void Configure(CnpcDefinition definition)
    {
        maxhp = definition.MaxHp;
        maxmp = definition.MaxMp;
        sizex = definition.Width * 0.5f;
        sizey = definition.Height * 0.5f;
        hitType = definition.HitType;
        floating = false;
        carryable_other_object = false;
    }

    internal void BindCharacter(string title, string pose)
    {
        animator = Mp.M2D.createBasicPxlAnimatorForRenderTicket(this, title, pose, true, DRAW_ORDER.PR0);
        animator.setAim((int)aim, 1);
        SpSetPose(pose, 0, string.Empty, true);
    }

    internal void SetVisible(bool visible)
    {
        if (animator != null) animator.alpha = visible ? 1f : 0f;
        NpcBodyVisibility.Set(this, visible);
    }

    public override bool isDamagingOrKo() => !is_alive;
    public override HITTYPE getHitType(M2Ray ray) => hitType switch
    {
        CnpcHitType.Player => HITTYPE.PR,
        CnpcHitType.Enemy => HITTYPE.EN,
        _ => HITTYPE.NONE,
    };

    public override void SpSetPose(string pose, int resetFrame = -1, string fixChange = "", bool forceAim = false)
    {
        if (animator == null) return;
        if (!string.IsNullOrEmpty(pose)) animator.setPose(pose, resetFrame);
        animator.setAim((int)aim, forceAim ? 1 : 0);
    }

    public override bool SpPoseIs(string pose) => animator?.poseIs(pose) == true;
    public override void SpMotionReset(int frame = 0) => animator?.animReset(frame);
}
