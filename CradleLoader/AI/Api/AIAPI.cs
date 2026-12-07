#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using m2d;
using nel;
using UnityEngine;

namespace CradleLoader.AI;

/// <summary>AI 行为框架的入口：生成 NPC、给躯体挂行为树、管理阵营、生成己方魔物、替换原版敌人和 NPC 的行为。</summary>
public static class AIAPI
{
    /// <summary>生成和查找由 CradleLoader 生成的 NPC（<see cref="AINpc"/>）。</summary>
    public static class Npcs
    {
        /// <summary>
        /// 在 <paramref name="map"/> 的 <paramref name="position"/>（地图坐标，单位格）生成一个 NPC。
        /// </summary>
        public static AINpc? Spawn(string definitionId, Map2d map, Vector2 position, string? instanceKey = null)
            => SpawnWithOptionalKey(NpcSpawnRequest.At(definitionId, map, position), instanceKey);

        /// <summary>在 <paramref name="map"/> 的具名锚点（标签点）<paramref name="anchorKey"/> 上生成一个 NPC。</summary>
        public static AINpc? SpawnAtAnchor(string definitionId, Map2d map, string anchorKey, string? instanceKey = null)
            => SpawnWithOptionalKey(NpcSpawnRequest.AtAnchor(definitionId, map, anchorKey), instanceKey);

        /// <summary>按 <paramref name="request"/> 生成一个 NPC，可同时指定 key、朝向、行为、参数和阵营。</summary>
        public static AINpc? Spawn(NpcSpawnRequest request) => NpcSpawner.Spawn(request);
        /// <summary>按实例 key 找已生成的 NPC；<paramref name="map"/> 省略时查当前地图，找不到或已失效时返回 <c>null</c>。</summary>
        public static AINpc? Find(string instanceKey, Map2d? map = null) => AIActorRegistry.FindNpc(instanceKey, map);
        /// <summary>列出一张地图上仍有效的已生成 NPC；<paramref name="map"/> 省略时为当前地图，没有当前地图时返回空列表。</summary>
        public static IReadOnlyList<AINpc> GetAll(Map2d? map = null) => AIActorRegistry.GetNpcs(map);

        static AINpc? SpawnWithOptionalKey(NpcSpawnRequest request, string? instanceKey)
        {
            if (instanceKey != null) request.WithKey(instanceKey);
            return NpcSpawner.Spawn(request);
        }
    }

    /// <summary>给已有的躯体（原版敌人、原版 NPC、<c>.cnpc</c> 躯体等）挂上 <see cref="AIActor"/>，以及查找和解除。</summary>
    public static class Actors
    {
        /// <summary>挂到一个 <c>M2Attackable</c> 躯体上（原版敌人，或 <c>.cnpc</c>、<c>custom.basic</c> 的躯体），返回它的 <see cref="AIActor"/>。</summary>
        public static AIActor? Attach(M2Attackable character) => AIActorRegistry.Attach(character);

        /// <summary>
        /// 挂到原版 NPC（M2EventItem）上。挂上行为后，原版 MovePat 换成行为树接管；事件脚本的 MovePat 命令在此期间被挡下，停止接管时补上。
        /// <see cref="AIActor.Character"/> 对原版 NPC 返回 null。
        /// </summary>
        public static AIActor? Attach(M2EventItem npc) => AIActorRegistry.AttachNpc(npc);

        /// <summary>找挂在 <paramref name="character"/> 上的 <see cref="AIActor"/>；没挂或已失效时返回 <c>null</c>。</summary>
        public static AIActor? Find(M2Attackable character) => AIActorRegistry.Find(character);
        /// <summary>找挂在原版 NPC <paramref name="npc"/> 上的 <see cref="AIActor"/>；没挂或已失效时返回 <c>null</c>。</summary>
        public static AIActor? Find(M2EventItem npc) => AIActorRegistry.Find(npc);
        /// <summary>列出一张地图上仍有效的全部 actor（含 <see cref="Npcs"/> 生成的 NPC）；<paramref name="map"/> 省略时为当前地图。</summary>
        public static IReadOnlyList<AIActor> GetAll(Map2d? map = null) => AIActorRegistry.GetActors(map);
        /// <summary>解除挂在 <paramref name="character"/> 上的 actor，还原原版 AI；没挂时返回 <c>false</c>。</summary>
        public static bool Detach(M2Attackable character) => AIActorRegistry.Detach(character);
        /// <summary>解除挂在原版 NPC <paramref name="npc"/> 上的 actor，还原原版 MovePat；没挂时返回 <c>false</c>。</summary>
        public static bool Detach(M2EventItem npc) => AIActorRegistry.Detach(npc);
    }

    /// <summary>
    /// 阵营表与覆盖。内置阵营 <see cref="Player"/>、<see cref="Enemy"/>、<see cref="Neutral"/>；默认 player 与 enemy 敌对，其余中立，同阵营友好。
    /// 阵营只影响 AI 的目标选择、行为树的 HitTarget，以及原版射线的否决（只能去掉命中，同为原版侧的两方不受影响）。
    /// </summary>
    public static class Factions
    {
        /// <summary>玩家侧阵营。</summary>
        public const string Player = "player";
        /// <summary>原版敌人的阵营。</summary>
        public const string Enemy = "enemy";
        /// <summary>未指定阵营时的中立阵营。</summary>
        public const string Neutral = "neutral";

        /// <summary>登记阵营 id：1 到 64 个字符，只允许小写字母、数字、下划线和点。重复登记无害。</summary>
        public static void Define(string id) => AiFactions.Define(id);

        /// <summary>设置两个已登记阵营的关系（对称）。同一阵营的关系固定为 <see cref="AIFactionRelation.Friendly"/>，传相同 id 会抛出异常。</summary>
        public static void SetRelation(string a, string b, AIFactionRelation relation) => AiFactions.SetRelation(a, b, relation);

        /// <summary>两个阵营的关系，未设置时按默认规则。</summary>
        public static AIFactionRelation RelationOf(string a, string b) => AiFactions.RelationOf(a, b);

        /// <summary>躯体的阵营：覆盖值优先，其次是生成时指定的阵营，再按类型（玩家侧、原版敌人）判定，都不是则为 <see cref="Neutral"/>。</summary>
        public static string Of(M2Mover mover) => AiFactions.Of(mover);

        /// <summary>
        /// 覆盖躯体的阵营；传 null 清除覆盖。对原版敌人还会替换它的搜索委托，使其找敌对阵营的目标。
        /// 阵营 id 未登记时抛出异常。
        /// </summary>
        public static void Set(M2Attackable character, string? faction)
        {
            if (character == null) throw new ArgumentNullException(nameof(character));
            AiFactions.SetFaction(character, faction);
        }

        /// <summary>已登记的阵营 id，按登记顺序。</summary>
        public static IReadOnlyList<string> All => AiFactions.Defined;
    }

    /// <summary>
    /// 己方魔物：生成一只原版敌人，阵营与色调由调用方指定。
    /// 阵营的效果见 <see cref="Factions"/>，色调乘在原版顶点色上。
    /// </summary>
    public static class Allies
    {
        /// <summary>
        /// 在 <paramref name="position"/> 生成一只原版敌人，设为 <paramref name="faction"/> 阵营，并套用 <see cref="DefaultTint"/> 与 <see cref="DefaultAura"/>。
        /// <paramref name="behaviorId"/> 不为空时挂上该行为。<paramref name="map"/> 省略时为当前地图，且只能是当前地图。
        /// 生成失败（敌人 id 未定义、资源还没载好（见 <see cref="Prepare"/>）、行为挂不上等）时记录错误并返回 null。
        /// 生成的敌人不经召唤器，原版召唤器的计数与回调都不会触发。
        /// </summary>
        /// <param name="enemyId">原版 ENEMYID 名，如 <c>SLIME_0</c>。</param>
        /// <param name="position">出生位置，地图坐标（单位格）。</param>
        /// <param name="behaviorId">要挂的行为 id；为 <c>null</c> 时不挂行为，只设阵营和色调。</param>
        /// <param name="faction">阵营 id，须已登记（见 <see cref="Factions.Define"/>），默认 <see cref="Factions.Player"/>。</param>
        /// <param name="map">目标地图；省略时为当前地图，传别的地图会失败。</param>
        public static AIActor? Spawn(string enemyId, Vector2 position, string? behaviorId = null, string faction = Factions.Player, Map2d? map = null)
            => AiAllySpawner.Spawn(enemyId, position, behaviorId, faction, map);

        /// <summary>
        /// 开始载入这种敌人的资源，返回是否已经载好。原版只在进图时为图上的敌人准备资源，
        /// 图打开后现生成的敌人要等资源载完：先调用它，等它返回 true 再 <see cref="Spawn"/>（没载好时 Spawn 返回 null 并记错误）。
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="enemyId"/> 不是原版定义的敌人。</exception>
        public static bool Prepare(string enemyId) => AiAllySpawner.Prepare(enemyId);

        /// <summary>设置原版敌人的色调（乘在顶点色上）。传 <see cref="Color.white"/> 清除。</summary>
        public static void SetTint(NelEnemy enemy, Color tint)
        {
            if (enemy == null) throw new ArgumentNullException(nameof(enemy));
            AiFactions.SetTint(enemy, tint);
        }

        /// <summary>
        /// 设置原版敌人身上那圈光晕的颜色（原版是红的）；传 null 恢复原版。<see cref="Spawn"/> 默认套用 <see cref="DefaultAura"/>（蓝）。
        /// 身体的乘法色调对红色的敌人几乎看不出变化，光晕才是分辨敌我的主要标记。
        /// </summary>
        public static void SetAura(NelEnemy enemy, Color? aura)
        {
            if (enemy == null) throw new ArgumentNullException(nameof(enemy));
            AiFactions.SetAura(enemy, aura);
        }

        /// <summary><see cref="Spawn"/> 套用的默认光晕颜色，初值为蓝 (0.25, 0.6, 1, 1)。改它不影响已生成的敌人。</summary>
        public static Color DefaultAura
        {
            get => AiFactions.DefaultAura;
            set => AiFactions.DefaultAura = value;
        }

        /// <summary><see cref="Spawn"/> 套用的默认色调，初值为浅蓝 (0.6, 0.85, 1, 1)。改它不影响已生成的敌人。</summary>
        public static Color DefaultTint
        {
            get => AiFactions.DefaultTint;
            set => AiFactions.DefaultTint = value;
        }
    }

    /// <summary>
    /// 替换原版敌人或原版 NPC 的行为：命中的对象改由行为树接管（敌人的决策与动作，NPC 的移动）。
    /// 规则在对象出现时生效，登记时 <see cref="AIReplaceOptions.ApplyToExisting"/> 为真则也作用于当前地图上已有的对象。
    /// 已由 <see cref="Actors.Attach(M2Attackable)"/> 或 <see cref="Actors.Attach(M2EventItem)"/> 手动挂过的对象不套规则。
    /// </summary>
    public static class Replace
    {
        /// <summary>替换某种原版敌人（<see cref="NelEnemy.id"/> 相等）。</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static AIReplaceRule Enemy(ENEMYID id, string behaviorId, AIReplaceOptions? options = null)
            => AIReplaceRegistry.Register("Enemy", id.ToString(), behaviorId, AIReplaceRegistry.OwnerOf(Assembly.GetCallingAssembly()),
                options, m => m is NelEnemy enemy && enemy.id == id);

        /// <summary>替换满足 <paramref name="match"/> 的原版敌人。谓词抛出的异常记入错误日志，视为不命中。</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static AIReplaceRule Enemy(Func<NelEnemy, bool> match, string behaviorId, AIReplaceOptions? options = null)
        {
            if (match == null) throw new ArgumentNullException(nameof(match));
            return AIReplaceRegistry.Register("Enemy", "custom", behaviorId, AIReplaceRegistry.OwnerOf(Assembly.GetCallingAssembly()),
                options, m => m is NelEnemy enemy && match(enemy));
        }

        /// <summary>替换指定地图（<c>Map2d.key</c>）上指定 key 的原版 NPC（<c>M2EventItem.key</c>）。</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static AIReplaceRule Npc(string mapKey, string npcKey, string behaviorId, AIReplaceOptions? options = null)
            => AIReplaceRegistry.Register("Npc", mapKey + "/" + npcKey, behaviorId, AIReplaceRegistry.OwnerOf(Assembly.GetCallingAssembly()),
                options, m => m is M2EventItem item && item.key == npcKey && item.Mp?.key == mapKey);

        /// <summary>替换满足 <paramref name="match"/> 的原版 NPC。谓词抛出的异常记入错误日志，视为不命中。</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static AIReplaceRule Npc(Func<M2EventItem, bool> match, string behaviorId, AIReplaceOptions? options = null)
        {
            if (match == null) throw new ArgumentNullException(nameof(match));
            return AIReplaceRegistry.Register("Npc", "custom", behaviorId, AIReplaceRegistry.OwnerOf(Assembly.GetCallingAssembly()),
                options, m => m is M2EventItem item && match(item));
        }

        /// <summary>当前有效的替换规则，登记顺序排列。已撤销的规则不列出。</summary>
        public static IReadOnlyList<AIReplaceRule> Rules => AIReplaceRegistry.Rules;
    }
}
