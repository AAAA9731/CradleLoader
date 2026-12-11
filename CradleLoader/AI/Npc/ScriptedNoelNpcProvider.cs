#nullable enable
using System;
using m2d;
using nel;
using UnityEngine;

namespace CradleLoader.AI;

internal sealed class ScriptedNoelNpcProvider : INpcBodyProvider
{
    public bool CanSpawn(string definitionId) =>
        definitionId == ScriptedNoel.DefinitionId || definitionId == BuiltInNpcIds.ShadowNoel;

    public NpcSpawnResult? Spawn(NpcSpawnRequest request, Vector2 position)
    {
        if (request.Map.M2D is not NelM2DBase game) return null;
        M2MoverPr? centerBefore = request.Map.Pr;
        PRNoel? playerBefore = game.PlayerNoel;
        ScriptedNoel body = ScriptedNoel.Create<ScriptedNoel>(request.Map, request.InstanceKey!, position);
        if (!ReferenceEquals(request.Map.Pr, centerBefore) || !ReferenceEquals(game.PlayerNoel, playerBefore))
        {
            body.destruct();
            throw new InvalidOperationException("The scripted Noel replaced the center player.");
        }
        return new NpcSpawnResult(body, body.destruct,
            visible => NpcBodyVisibility.Set(body, visible), defaultFaction: AIAPI.Factions.Player);
    }
}
