#nullable enable
using m2d;
using nel;
using UnityEngine;

namespace CradleLoader.AI;

internal sealed class CityCasterNpcProvider : INpcBodyProvider
{
    public bool CanSpawn(string definitionId)
        => definitionId == BuiltInNpcIds.CityCasterDefault || definitionId == BuiltInNpcIds.CityCasterTd;

    public NpcSpawnResult? Spawn(NpcSpawnRequest request, Vector2 position)
    {
        NelM2DBase? game = M2DBase.Instance as NelM2DBase;
        CityCasterManager? manager = game?.CITYCM;
        if (manager == null) return null;
        string aiKey = request.DefinitionId == BuiltInNpcIds.CityCasterTd ? "td" : string.Empty;
        if (!manager.Summon(position.x, position.y, aiKey, out M2CityCaster mover)) return null;
        M2Attackable character = mover;
        return new NpcSpawnResult(character, mover.destruct,
            visible => NpcBodyVisibility.Set(mover, visible), defaultFaction: "player");
    }
}
