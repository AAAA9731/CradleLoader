#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using CradleLoader.AI.Registration;
using CradleLoader.Res.Pxls;
using m2d;
using nel;
using UnityEngine;

namespace CradleLoader.AI;

/// <summary>Entry point of the AI behavior framework: spawn NPCs, attach behavior trees to bodies, manage factions, spawn allied monsters, and replace the behavior of vanilla enemies and NPCs.</summary>
public static class AIAPI
{
    /// <summary>Spawns and finds NPCs spawned by CradleLoader (<see cref="AINpc"/>).</summary>
    public static class Npcs
    {
        /// <summary>
        /// Spawns an NPC at <paramref name="position"/> (map coordinates, in tiles) on <paramref name="map"/>.
        /// </summary>
        public static AINpc? Spawn(string definitionId, Map2d map, Vector2 position, string? instanceKey = null)
            => SpawnWithOptionalKey(NpcSpawnRequest.At(definitionId, map, position), instanceKey);

        /// <summary>Spawns an NPC on the named anchor (label point) <paramref name="anchorKey"/> of <paramref name="map"/>.</summary>
        public static AINpc? SpawnAtAnchor(string definitionId, Map2d map, string anchorKey, string? instanceKey = null)
            => SpawnWithOptionalKey(NpcSpawnRequest.AtAnchor(definitionId, map, anchorKey), instanceKey);

        /// <summary>Spawns an NPC from <paramref name="request"/>, which can set key, facing, behavior, parameters and faction together.</summary>
        public static AINpc? Spawn(NpcSpawnRequest request) => NpcSpawner.Spawn(request);
        /// <summary>Finds a spawned NPC by instance key; <paramref name="map"/> defaults to the current map. Returns <c>null</c> if not found or no longer valid.</summary>
        public static AINpc? Find(string instanceKey, Map2d? map = null) => AIActorRegistry.FindNpc(instanceKey, map);
        /// <summary>Lists the still-valid spawned NPCs on a map; <paramref name="map"/> defaults to the current map. Returns an empty list if there is no current map.</summary>
        public static IReadOnlyList<AINpc> GetAll(Map2d? map = null) => AIActorRegistry.GetNpcs(map);

        /// <summary>Lists registered .cnpc definitions by ID. Built-in NPCs and spawned instances are separate from these definitions.</summary>
        public static IReadOnlyList<CnpcDefinition> GetDefinitions() => CnpcRegistry.Snapshot.Values
            .Select(submission => submission.Definition)
            .OrderBy(definition => definition.Id, StringComparer.Ordinal)
            .ToArray();

        /// <summary>Resolves the registered character resource for a .cnpc definition, for example to render a preview. Returns null for an unknown ID.</summary>
        public static PxlsCharacterHandle? GetCharacterResource(string definitionId) =>
            CnpcRegistry.TryGet(definitionId, out CnpcSubmission submission) ? submission.Resource() : null;

        static AINpc? SpawnWithOptionalKey(NpcSpawnRequest request, string? instanceKey)
        {
            if (instanceKey != null) request.WithKey(instanceKey);
            return NpcSpawner.Spawn(request);
        }
    }

    /// <summary>Attaches an <see cref="AIActor"/> to existing bodies (vanilla enemies, vanilla NPCs, <c>.cnpc</c> bodies and so on), and finds and detaches them.</summary>
    public static class Actors
    {
        /// <summary>Attaches to an <c>M2Attackable</c> body (a vanilla enemy, or a <c>.cnpc</c> or <c>custom.basic</c> body) and returns its <see cref="AIActor"/>.</summary>
        public static AIActor? Attach(M2Attackable character) => AIActorRegistry.Attach(character);

        /// <summary>
        /// Attaches to a vanilla NPC (M2EventItem). While attached, the behavior tree takes over from the vanilla MovePat; MovePat commands from event scripts are held back meanwhile and applied when the takeover stops.
        /// <see cref="AIActor.Character"/> returns null for vanilla NPCs.
        /// </summary>
        public static AIActor? Attach(M2EventItem npc) => AIActorRegistry.AttachNpc(npc);

        /// <summary>Finds the <see cref="AIActor"/> attached to <paramref name="character"/>; <c>null</c> if none is attached or it is no longer valid.</summary>
        public static AIActor? Find(M2Attackable character) => AIActorRegistry.Find(character);
        /// <summary>Finds the <see cref="AIActor"/> attached to the vanilla NPC <paramref name="npc"/>; <c>null</c> if none is attached or it is no longer valid.</summary>
        public static AIActor? Find(M2EventItem npc) => AIActorRegistry.Find(npc);
        /// <summary>Lists all still-valid actors on a map (including NPCs spawned by <see cref="Npcs"/>); <paramref name="map"/> defaults to the current map.</summary>
        public static IReadOnlyList<AIActor> GetAll(Map2d? map = null) => AIActorRegistry.GetActors(map);
        /// <summary>Detaches the actor from <paramref name="character"/> and restores the vanilla AI; returns <c>false</c> if none is attached.</summary>
        public static bool Detach(M2Attackable character) => AIActorRegistry.Detach(character);
        /// <summary>Detaches the actor from the vanilla NPC <paramref name="npc"/> and restores the vanilla MovePat; returns <c>false</c> if none is attached.</summary>
        public static bool Detach(M2EventItem npc) => AIActorRegistry.Detach(npc);
    }

    /// <summary>
    /// Faction table and overrides. Built-in factions are <see cref="Player"/>, <see cref="Enemy"/> and <see cref="Neutral"/>; by default player and enemy are hostile, everything else is neutral, and a faction is friendly to itself.
    /// Factions only affect AI target selection, the behavior tree's HitTarget, and vetoing vanilla ray hits (a veto can only remove a hit; two vanilla-side parties are unaffected).
    /// </summary>
    public static class Factions
    {
        /// <summary>Player-side faction.</summary>
        public const string Player = "player";
        /// <summary>Faction of vanilla enemies.</summary>
        public const string Enemy = "enemy";
        /// <summary>Neutral faction used when none is specified.</summary>
        public const string Neutral = "neutral";

        /// <summary>Registers a faction id: 1 to 64 characters, only lowercase letters, digits, underscores and dots. Registering it again is harmless.</summary>
        public static void Define(string id) => AiFactions.Define(id);

        /// <summary>Sets the relation between two registered factions (symmetric). A faction's relation to itself is always <see cref="AIFactionRelation.Friendly"/>; passing the same id twice throws.</summary>
        public static void SetRelation(string a, string b, AIFactionRelation relation) => AiFactions.SetRelation(a, b, relation);

        /// <summary>Relation between two factions; the default rules apply if not set.</summary>
        public static AIFactionRelation RelationOf(string a, string b) => AiFactions.RelationOf(a, b);

        /// <summary>A body's faction: the override first, then the faction given at spawn, then by type (player side, vanilla enemy); otherwise <see cref="Neutral"/>.</summary>
        public static string Of(M2Mover mover) => AiFactions.Of(mover);

        /// <summary>
        /// Overrides a body's faction; pass null to clear the override. For vanilla enemies it also replaces their search delegate so they look for targets in hostile factions.
        /// Throws if the faction id is not registered.
        /// </summary>
        public static void Set(M2Attackable character, string? faction)
        {
            if (character == null) throw new ArgumentNullException(nameof(character));
            AiFactions.SetFaction(character, faction);
        }

        /// <summary>Registered faction ids, in registration order.</summary>
        public static IReadOnlyList<string> All => AiFactions.Defined;
    }

    /// <summary>
    /// Allied monsters: spawns a vanilla enemy with a faction and tint chosen by the caller.
    /// See <see cref="Factions"/> for what factions do; the tint is multiplied with the vanilla vertex color.
    /// </summary>
    public static class Allies
    {
        /// <summary>
        /// Spawns a vanilla enemy at <paramref name="position"/> in faction <paramref name="faction"/>, applying <see cref="DefaultTint"/> and <see cref="DefaultAura"/>.
        /// Attaches the behavior if <paramref name="behaviorId"/> is not empty. <paramref name="map"/> defaults to the current map and can only be the current map.
        /// On failure (undefined enemy id, resources not loaded yet (see <see cref="Prepare"/>), behavior cannot be attached, etc.) logs an error and returns null.
        /// The enemy is not spawned through a summoner, so vanilla summoner counters and callbacks do not fire.
        /// </summary>
        /// <param name="enemyId">The game's ENEMYID name, such as <c>SLIME_0</c>.</param>
        /// <param name="position">Spawn position, in map coordinates (tiles).</param>
        /// <param name="behaviorId">Id of the behavior to attach; with <c>null</c> no behavior is attached and only the faction and tint are set.</param>
        /// <param name="faction">Faction id, which must be registered (see <see cref="Factions.Define"/>); defaults to <see cref="Factions.Player"/>.</param>
        /// <param name="map">Target map; defaults to the current map, and passing another map fails.</param>
        public static AIActor? Spawn(string enemyId, Vector2 position, string? behaviorId = null, string faction = Factions.Player, Map2d? map = null)
            => AiAllySpawner.Spawn(enemyId, position, behaviorId, faction, map);

        /// <summary>
        /// Starts loading this enemy's resources and returns whether they are ready. The game only prepares resources for the enemies on a map when entering it;
        /// enemies spawned after the map opens must wait for their resources: call this first and <see cref="Spawn"/> once it returns true (before that Spawn returns null and logs an error).
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="enemyId"/> is not an enemy defined by the game.</exception>
        public static bool Prepare(string enemyId) => AiAllySpawner.Prepare(enemyId);

        /// <summary>Sets a vanilla enemy's tint (multiplied with the vertex color). Pass <see cref="Color.white"/> to clear it.</summary>
        public static void SetTint(NelEnemy enemy, Color tint)
        {
            if (enemy == null) throw new ArgumentNullException(nameof(enemy));
            AiFactions.SetTint(enemy, tint);
        }

        /// <summary>
        /// Sets the color of the aura around a vanilla enemy (red in the game); pass null to restore the vanilla one. <see cref="Spawn"/> applies <see cref="DefaultAura"/> (blue) by default.
        /// A multiplied body tint barely shows on red enemies, so the aura is the main friend-or-foe marker.
        /// </summary>
        public static void SetAura(NelEnemy enemy, Color? aura)
        {
            if (enemy == null) throw new ArgumentNullException(nameof(enemy));
            AiFactions.SetAura(enemy, aura);
        }

        /// <summary>Default aura color applied by <see cref="Spawn"/>; initially blue (0.25, 0.6, 1, 1). Changing it does not affect enemies already spawned.</summary>
        public static Color DefaultAura
        {
            get => AiFactions.DefaultAura;
            set => AiFactions.DefaultAura = value;
        }

        /// <summary>Default tint applied by <see cref="Spawn"/>; initially light blue (0.6, 0.85, 1, 1). Changing it does not affect enemies already spawned.</summary>
        public static Color DefaultTint
        {
            get => AiFactions.DefaultTint;
            set => AiFactions.DefaultTint = value;
        }
    }

    /// <summary>
    /// Replaces the behavior of vanilla enemies or vanilla NPCs: matching objects are taken over by a behavior tree (decisions and actions for enemies, movement for NPCs).
    /// Rules take effect when an object appears; if <see cref="AIReplaceOptions.ApplyToExisting"/> is true at registration, they also apply to objects already on the current map.
    /// Objects already attached manually with <see cref="Actors.Attach(M2Attackable)"/> or <see cref="Actors.Attach(M2EventItem)"/> are not subject to rules.
    /// </summary>
    public static class Replace
    {
        /// <summary>Replaces one kind of vanilla enemy (equal <see cref="NelEnemy.id"/>).</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static AIReplaceRule Enemy(ENEMYID id, string behaviorId, AIReplaceOptions? options = null)
            => AIReplaceRegistry.Register("Enemy", id.ToString(), behaviorId, AIReplaceRegistry.OwnerOf(Assembly.GetCallingAssembly()),
                options, m => m is NelEnemy enemy && enemy.id == id);

        /// <summary>Replaces vanilla enemies matching <paramref name="match"/>. Exceptions thrown by the predicate are logged as errors and count as no match.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static AIReplaceRule Enemy(Func<NelEnemy, bool> match, string behaviorId, AIReplaceOptions? options = null)
        {
            if (match == null) throw new ArgumentNullException(nameof(match));
            return AIReplaceRegistry.Register("Enemy", "custom", behaviorId, AIReplaceRegistry.OwnerOf(Assembly.GetCallingAssembly()),
                options, m => m is NelEnemy enemy && match(enemy));
        }

        /// <summary>Replaces the vanilla NPC with the given key (<c>M2EventItem.key</c>) on the given map (<c>Map2d.key</c>).</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static AIReplaceRule Npc(string mapKey, string npcKey, string behaviorId, AIReplaceOptions? options = null)
            => AIReplaceRegistry.Register("Npc", mapKey + "/" + npcKey, behaviorId, AIReplaceRegistry.OwnerOf(Assembly.GetCallingAssembly()),
                options, m => m is M2EventItem item && item.key == npcKey && item.Mp?.key == mapKey);

        /// <summary>Replaces vanilla NPCs matching <paramref name="match"/>. Exceptions thrown by the predicate are logged as errors and count as no match.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static AIReplaceRule Npc(Func<M2EventItem, bool> match, string behaviorId, AIReplaceOptions? options = null)
        {
            if (match == null) throw new ArgumentNullException(nameof(match));
            return AIReplaceRegistry.Register("Npc", "custom", behaviorId, AIReplaceRegistry.OwnerOf(Assembly.GetCallingAssembly()),
                options, m => m is M2EventItem item && match(item));
        }

        /// <summary>Replacement rules currently in effect, in registration order. Revoked rules are not listed.</summary>
        public static IReadOnlyList<AIReplaceRule> Rules => AIReplaceRegistry.Rules;
    }
}
