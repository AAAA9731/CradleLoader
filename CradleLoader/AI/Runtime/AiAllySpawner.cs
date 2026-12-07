#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using CradleLoader.API;
using HarmonyLib;
using m2d;
using nel;
using PixelLiner;
using UnityEngine;
using XX;

namespace CradleLoader.AI;

/// <summary>
/// 己方魔物的生成（<see cref="AIAPI.Allies.Spawn"/>）。流程与原版 <c>SummonerPlayer</c> 的突然出场一致，但不经召唤器：
/// 资源载好（<see cref="Prepare"/>）→ <c>NDAT.createByKey</c> → 设位置、key、smn_xorsp → <c>assignMover</c>（里面调 appear，NAI 在 appear 里创建）
/// → <c>setTo</c> → <c>quitSummonAndAppear</c>。Summoner 为 null，原版召唤器的计数与回调都不会执行。
/// </summary>
internal static class AiAllySpawner
{
    static long nextKey;

    // Prepare 调 NDAT.getResources 期间，loadMaterialPxl 后缀把这种敌人要用的 PXL 记在这里。
    static List<PxlCharacter>? capturing;

    internal static void OnPxlRequested(PxlCharacter? pc) => capturing?.Add(pc!);

    /// <summary>资源状态：全部载好、还在载、有一个载入失败（PXL 出错或取不到）。</summary>
    internal enum ResourceState
    {
        Ready,
        Loading,
        Failed,
    }

    /// <summary>
    /// 开始（或继续）载入敌人的资源（原版 <c>NDAT.getResources</c>），返回它的 PXL 是否都已载好。
    /// 原版只在进图时为图上的敌人准备资源；图已打开时现生成的敌人要等 PXL 载完才能生成。
    /// </summary>
    internal static bool Prepare(string enemyId) => PrepareResources(enemyId) == ResourceState.Ready;

    static ResourceState PrepareResources(string enemyId)
    {
        if (string.IsNullOrEmpty(enemyId) || !NDAT.getTypeAndId(enemyId).valid)
            throw new ArgumentException($"Enemy id '{enemyId}' is not defined.", nameof(enemyId));
        if (!(CLAPI.Game.World.CurrentMap?.M2D is NelM2DBase m2d)) return ResourceState.Loading;

        var pcs = new List<PxlCharacter>();
        capturing = pcs;
        try
        {
            NDAT.getResources(m2d, enemyId);
        }
        finally
        {
            capturing = null;
        }
        // 先查失败项，避免已报错的 PXL 被当成仍在载入。
        foreach (PxlCharacter pc in pcs)
        {
            if (pc == null || pc.errorOccured()) return ResourceState.Failed;
        }
        foreach (PxlCharacter pc in pcs)
        {
            if (!pc.isLoadCompleted()) return ResourceState.Loading;
        }
        return ResourceState.Ready;
    }

    internal static AIActor? Spawn(string enemyId, Vector2 position, string? behaviorId, string faction, Map2d? map)
    {
        try
        {
            Map2d? target = map ?? CLAPI.Game.World.CurrentMap;
            if (target == null || target.closed || !ReferenceEquals(target, CLAPI.Game.World.CurrentMap))
                return Fail("The target map is not the current writable map.");
            if (!(target.M2D is NelM2DBase m2d)) return Fail("The target map is not a Nel map.");
            if (string.IsNullOrEmpty(enemyId) || !NDAT.getTypeAndId(enemyId).valid)
                return Fail($"Enemy id '{enemyId}' is not defined.");
            if (!AiFactions.IsDefined(faction)) return Fail($"Faction '{faction}' is not defined.");
            ResourceState resources = PrepareResources(enemyId);
            if (resources == ResourceState.Failed) return Fail($"The resources of '{enemyId}' failed to load.");
            if (resources == ResourceState.Loading)
                return Fail($"The resources of '{enemyId}' are still loading. Call AIAPI.Allies.Prepare(\"{enemyId}\") first and spawn once it returns true.");

            long n = Interlocked.Increment(ref nextKey);
            NelEnemy? enemy = NDAT.createByKey(target, enemyId, "-Ally-" + n + "-");
            if (enemy == null) return Fail($"Enemy '{enemyId}' could not be created.");
            try
            {
                return Setup(target, enemy, enemyId, n, position, behaviorId, faction);
            }
            catch
            {
                Discard(target, enemy);
                throw;
            }
        }
        catch (Exception ex)
        {
            CLAPI.Errors.Report(ex, $"CradleLoader.AI.Allies.Spawn '{enemyId}'");
            return null;
        }
    }

    /// <summary>设位置、阵营和色调，交给原版出场，再挂 AI。抛出异常时由调用方撤掉敌人。</summary>
    static AIActor? Setup(Map2d target, NelEnemy enemy, string enemyId, long n, Vector2 position, string? behaviorId, string faction)
    {
        enemy.smn_xorsp = XX.X.XORSP();
        enemy.key = enemyId + "_ally_" + n;
        Vector3 local = enemy.transform.localPosition;
        local.x = target.map2ux(position.x);
        local.y = target.map2uy(position.y);
        enemy.transform.localPosition = local;

        AiFactions.SetFaction(enemy, faction);
        AiFactions.SetTint(enemy, AiFactions.DefaultTint);
        AiFactions.SetAura(enemy, AiFactions.DefaultAura);

        target.assignMover(enemy);
        enemy.setTo(position.x, position.y);
        enemy.quitSummonAndAppear();
        AiFactions.RefreshSearch(enemy);

        AIActor actor = AIActorRegistry.Attach(enemy)!;
        if (behaviorId != null && !actor.AttachBehavior(behaviorId))
        {
            Discard(target, enemy);
            return Fail($"Behavior '{behaviorId}' could not be attached to ally '{enemyId}'.");
        }
        return actor;
    }

    /// <summary>撤掉生成到一半或挂行为失败的敌人。每一步单独兜住，一步失败不影响后面的清理。</summary>
    static void Discard(Map2d map, NelEnemy enemy)
    {
        Try(() => AIActorRegistry.Detach(enemy));
        // 覆盖表按躯体引用存，destruct 后的条目要等地图关闭才删。
        Try(() => AiFactions.SetFaction(enemy, null));
        Try(() => AiFactions.SetTint(enemy, null));
        Try(() => AiFactions.SetAura(enemy, null));
        Try(() => map.removeMover(enemy));
        Try(() => enemy.destruct());
    }

    static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Plugin.Logger.LogWarning("[CradleLoader.AI] Cleaning up a failed ally spawn: " + ex.Message);
        }
    }

    static AIActor? Fail(string message)
    {
        CLAPI.Errors.Report(new InvalidOperationException(message), "CradleLoader.AI.Allies.Spawn");
        return null;
    }
}

/// <summary>记下 <see cref="AiAllySpawner.Prepare"/> 期间原版为敌人请求的 PXL，用来判断资源是否载好。</summary>
[HarmonyPatch(typeof(M2DBase), nameof(M2DBase.loadMaterialPxl),
    new[] { typeof(string), typeof(string), typeof(PxlCharacter), typeof(MTIOneImage), typeof(bool), typeof(bool), typeof(bool) },
    new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Out, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal })]
internal static class Patch_M2DBase_loadMaterialPxl_AllyResources
{
    static void Postfix(ref PxlCharacter PcOut) => AiAllySpawner.OnPxlRequested(PcOut);
}
