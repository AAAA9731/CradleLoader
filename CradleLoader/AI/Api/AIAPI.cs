#nullable enable
using System.Collections.Generic;
using m2d;
using UnityEngine;

namespace CradleLoader.AI;

public static class AIAPI
{
    public static class Npcs
    {
        public static AINpc? Spawn(string definitionId, Map2d map, Vector2 position, string? instanceKey = null)
            => SpawnWithOptionalKey(NpcSpawnRequest.At(definitionId, map, position), instanceKey);

        public static AINpc? SpawnAtAnchor(string definitionId, Map2d map, string anchorKey, string? instanceKey = null)
            => SpawnWithOptionalKey(NpcSpawnRequest.AtAnchor(definitionId, map, anchorKey), instanceKey);

        public static AINpc? Spawn(NpcSpawnRequest request) => NpcSpawner.Spawn(request);
        public static AINpc? Find(string instanceKey, Map2d? map = null) => AIActorRegistry.FindNpc(instanceKey, map);
        public static IReadOnlyList<AINpc> GetAll(Map2d? map = null) => AIActorRegistry.GetNpcs(map);

        static AINpc? SpawnWithOptionalKey(NpcSpawnRequest request, string? instanceKey)
        {
            if (instanceKey != null) request.WithKey(instanceKey);
            return NpcSpawner.Spawn(request);
        }
    }

    public static class Actors
    {
        public static AIActor? Attach(M2Attackable character) => AIActorRegistry.Attach(character);
        public static AIActor? Find(M2Attackable character) => AIActorRegistry.Find(character);
        public static IReadOnlyList<AIActor> GetAll(Map2d? map = null) => AIActorRegistry.GetActors(map);
        public static bool Detach(M2Attackable character) => AIActorRegistry.Detach(character);
    }
}
