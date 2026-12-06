#nullable enable
using System;
using System.Collections.Generic;
using CradleLoader.API;
using m2d;
using nel;
using UnityEngine;

namespace CradleLoader.AI;

/// <summary>
/// 阵营表、躯体的阵营覆盖与换色。阵营决定敌对关系，也影响原版命中：HITTYPE 的 PR、EN 两位由 <see cref="SideBits"/> 从阵营换算，
/// 原版射线的否决由 <see cref="Vetoes"/> 处理。
/// </summary>
internal static class AiFactions
{
    internal const string Player = "player";
    internal const string Enemy = "enemy";
    internal const string Neutral = "neutral";

    /// <summary>
    /// 覆盖项：阵营、身体色调、光晕颜色、原版搜索委托都为空时删掉。<see cref="Map"/> 为 null 的（玩家，跨图存在）只在躯体 destruct 时删；
    /// 其余在所在地图关闭时删。<see cref="OriginalSearch"/> 在阵营覆盖期间保存原版的 FD_SearchPlayer，清除覆盖时还原。
    /// </summary>
    internal sealed class Entry
    {
        internal string? Faction;
        internal Color? Tint;
        internal Color? Aura;
        internal Map2d? Map;
        internal NAI.FnSearchPlayer? OriginalSearch;
    }

    static readonly List<string> defined = new List<string> { Player, Enemy, Neutral };
    static readonly Dictionary<(string, string), AIFactionRelation> relations = new Dictionary<(string, string), AIFactionRelation>();
    static readonly Dictionary<M2Mover, Entry> entries = new Dictionary<M2Mover, Entry>(new MoverComparer());
    static bool subscribed;

    /// <summary>己方魔物的默认色调（浅蓝）。乘在原版顶点色上。</summary>
    internal static Color DefaultTint = new Color(0.6f, 0.85f, 1f, 1f);

    /// <summary>
    /// 己方魔物的默认光晕颜色（蓝）。原版光晕是红的（<c>EnemyMeshDrawer.border_color_default</c>）。
    /// </summary>
    internal static Color DefaultAura = new Color(0.25f, 0.6f, 1f, 1f);

    internal static IReadOnlyList<string> Defined => defined;

    /// <summary>有任何覆盖项（阵营、色调、光晕或原版搜索委托）的躯体存在时为真，各热路径据此早退。</summary>
    internal static bool HasEntries => entries.Count > 0;

    internal static void Initialize()
    {
        if (subscribed) return;
        subscribed = true;
        CLAPI.Game.Callbacks.MapClosed += OnMapClosed;
    }

    static void OnMapClosed(object? sender, MapEventArgs data)
    {
        Map2d closed = data.Map;
        var remove = new List<M2Mover>();
        foreach (KeyValuePair<M2Mover, Entry> pair in entries)
            if (pair.Key.destructed || ReferenceEquals(pair.Value.Map, closed)) remove.Add(pair.Key);
        foreach (M2Mover mover in remove) entries.Remove(mover);
    }

    internal static void Define(string id)
    {
        if (!IsValidId(id)) throw new ArgumentException("Faction id must be 1-64 characters of a-z, 0-9, '_' or '.': " + id, nameof(id));
        if (!defined.Contains(id)) defined.Add(id);
    }

    internal static bool IsDefined(string? id) => id != null && defined.Contains(id);

    /// <summary>阵营 id 的格式：1-64 个 a-z、0-9、'_' 或 '.'。不检查是否已 <see cref="Define"/>。</summary>
    internal static bool IsValidId(string? id)
    {
        if (string.IsNullOrEmpty(id) || id!.Length > 64) return false;
        foreach (char c in id)
        {
            bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '.';
            if (!ok) return false;
        }
        return true;
    }

    internal static void SetRelation(string a, string b, AIFactionRelation relation)
    {
        RequireDefined(a, nameof(a));
        RequireDefined(b, nameof(b));
        if (a == b) throw new ArgumentException("The relation of a faction with itself is fixed to Friendly.", nameof(b));
        relations[Key(a, b)] = relation;
    }

    internal static AIFactionRelation RelationOf(string a, string b)
    {
        if (a == b) return AIFactionRelation.Friendly;
        if (relations.TryGetValue(Key(a, b), out AIFactionRelation set)) return set;
        return DefaultRelation(a, b);
    }

    /// <summary>未经 <see cref="SetRelation"/> 修改的两阵营关系：玩家与敌人敌对，其余中立。</summary>
    static AIFactionRelation DefaultRelation(string a, string b)
        => (a == Player && b == Enemy) || (a == Enemy && b == Player) ? AIFactionRelation.Hostile : AIFactionRelation.Neutral;

    static (string, string) Key(string a, string b)
        => string.CompareOrdinal(a, b) <= 0 ? (a, b) : (b, a);

    /// <summary>当前不是默认值的关系，供调试面板列出。</summary>
    internal static List<(string A, string B, AIFactionRelation Relation)> ExplicitRelations()
    {
        var result = new List<(string, string, AIFactionRelation)>();
        foreach (KeyValuePair<(string, string), AIFactionRelation> pair in relations)
        {
            if (pair.Value != DefaultRelation(pair.Key.Item1, pair.Key.Item2))
                result.Add((pair.Key.Item1, pair.Key.Item2, pair.Value));
        }
        return result;
    }

    static void RequireDefined(string id, string param)
    {
        if (!IsDefined(id)) throw new ArgumentException($"Faction '{id}' is not defined. Call Factions.Define first.", param);
    }

    /// <summary>
    /// 躯体的阵营：覆盖 &gt; 生成时指定的默认阵营（<see cref="AINpc.DefaultFaction"/>）&gt; 玩家侧（<see cref="M2AttackableP"/>）=player
    /// &gt; 原版敌人（<see cref="NelEnemy"/>）=enemy &gt; neutral。
    /// </summary>
    internal static string Of(M2Mover? mover)
    {
        if (mover == null) return Neutral;
        if (TryGetFaction(mover, out string? faction)) return faction!;
        if (AIActorRegistry.Find(mover) is AINpc npc && npc.DefaultFaction != null) return npc.DefaultFaction;
        if (mover is M2AttackableP) return Player;
        if (mover is NelEnemy) return Enemy;
        return Neutral;
    }

    /// <summary>
    /// <paramref name="map"/> 上有没有覆盖了阵营、又与敌人侧敌对的非玩家类躯体（比如己方魔物）。
    /// 原版敌人的射线只有 PR 位，打不到这类躯体（PR 分支只认 <see cref="M2AttackableP"/>），要临时补上 EN 位，见 AIFactionPatches。
    /// </summary>
    internal static bool HasNonPlayerBodiesHostileToEnemies(Map2d? map)
    {
        if (entries.Count == 0) return false;
        foreach (KeyValuePair<M2Mover, Entry> pair in entries)
        {
            M2Mover mover = pair.Key;
            if (pair.Value.Faction == null || mover == null || mover.destructed || mover is M2AttackableP) continue;
            if (map != null && !ReferenceEquals(mover.Mp, map)) continue;
            if ((SideBits(pair.Value.Faction) & (int)HITTYPE.PR) != 0) return true;
        }

        return false;
    }

    /// <summary>仅取覆盖的阵营；没有覆盖或覆盖已失效时返回 false。</summary>
    internal static bool TryGetFaction(M2Mover mover, out string? faction)
    {
        faction = null;
        if (entries.Count == 0 || mover == null || mover.destructed) return false;
        if (!entries.TryGetValue(mover, out Entry? entry) || entry.Faction == null) return false;
        faction = entry.Faction;
        return true;
    }

    internal static bool TryGetAura(M2Mover mover, out Color aura)
    {
        aura = Color.white;
        if (entries.Count == 0 || mover == null) return false;
        if (!entries.TryGetValue(mover, out Entry? entry) || entry.Aura == null) return false;
        aura = entry.Aura.Value;
        return true;
    }

    /// <summary>光晕颜色；<paramref name="aura"/> 为 null 时恢复原版。下一次画光晕时生效。</summary>
    internal static void SetAura(M2Mover mover, Color? aura)
    {
        if (mover == null) throw new ArgumentNullException(nameof(mover));
        Entry? entry = EntryOf(mover, create: aura.HasValue);
        if (entry != null)
        {
            entry.Aura = aura;
            Compact(mover, entry);
        }
    }

    internal static bool TryGetTint(M2Mover mover, out Color tint)
    {
        tint = Color.white;
        if (entries.Count == 0 || mover == null) return false;
        if (!entries.TryGetValue(mover, out Entry? entry) || entry.Tint == null) return false;
        tint = entry.Tint.Value;
        return true;
    }

    internal static void SetFaction(M2Mover mover, string? faction)
    {
        if (mover == null) throw new ArgumentNullException(nameof(mover));
        if (faction != null) RequireDefined(faction, nameof(faction));
        Entry? entry = EntryOf(mover, create: faction != null);
        if (entry != null)
        {
            entry.Faction = faction;
            Compact(mover, entry);
        }
        RefreshSearch(mover);
    }

    /// <summary>换色；<paramref name="tint"/> 为 null 或白色时清除。对原版敌人置 need_fine_mesh，下一次绘制时重建网格。</summary>
    internal static void SetTint(M2Mover mover, Color? tint)
    {
        if (mover == null) throw new ArgumentNullException(nameof(mover));
        if (tint.HasValue && tint.Value == Color.white) tint = null;
        Entry? entry = EntryOf(mover, create: tint.HasValue);
        if (entry != null)
        {
            entry.Tint = tint;
            Compact(mover, entry);
        }
        if (mover is NelEnemy enemy && enemy.Anm != null) enemy.Anm.need_fine_mesh = true;
    }

    /// <summary>玩家（<see cref="M2MoverPr"/>）跨图存在，覆盖不随所在地图关闭而删除。</summary>
    static bool SpansMaps(M2Mover mover) => mover is M2MoverPr;

    static Entry? EntryOf(M2Mover mover, bool create)
    {
        if (entries.TryGetValue(mover, out Entry? entry)) return entry;
        if (!create) return null;
        entry = new Entry { Map = SpansMaps(mover) ? null : (mover.Mp ?? CLAPI.Game.World.CurrentMap) };
        entries[mover] = entry;
        return entry;
    }

    static void Compact(M2Mover mover, Entry entry)
    {
        if (entry.Faction == null && entry.Tint == null && entry.Aura == null && entry.OriginalSearch == null) entries.Remove(mover);
    }

    /// <summary>
    /// 原版敌人的 NAI 搜索委托：有阵营覆盖时换成 <see cref="FindHostileTarget"/>，首次替换前的委托存进 <see cref="Entry.OriginalSearch"/>；
    /// 清除覆盖时还原它，没有存过则还原 <c>SearchPlayerDefault</c>（原版 NAI 在 FD_SearchPlayer 为 null 时也会设成它）。
    /// NAI 在 <c>NelEnemy.appear</c> 时才创建，在那之前调用无效。
    /// </summary>
    internal static void RefreshSearch(M2Mover mover)
    {
        if (mover is not NelEnemy enemy) return;
        NAI? nai = enemy.getAI();
        if (nai == null) return;
        if (TryGetFaction(mover, out _))
        {
            Entry entry = entries[mover];
            if (entry.OriginalSearch == null && nai.FD_SearchPlayer != null && !IsOwnSearch(nai.FD_SearchPlayer))
                entry.OriginalSearch = nai.FD_SearchPlayer;
            nai.FD_SearchPlayer = new NAI.FnSearchPlayer(FindHostileTarget);
            return;
        }
        NAI.FnSearchPlayer? original = null;
        if (entries.TryGetValue(mover, out Entry? stored))
        {
            original = stored.OriginalSearch;
            stored.OriginalSearch = null;
            Compact(mover, stored);
        }
        if (IsOwnSearch(nai.FD_SearchPlayer)) nai.FD_SearchPlayer = original ?? new NAI.FnSearchPlayer(nai.SearchPlayerDefault);
    }

    static bool IsOwnSearch(NAI.FnSearchPlayer? search) => search != null && search.Method.DeclaringType == typeof(AiFactions);

    /// <summary>
    /// 有阵营覆盖的敌人用的搜索：照原版 <c>NAI.SearchPlayerDefaultS</c>，只是候选从玩家侧换成场上所有与它敌对的躯体。
    /// 感知（醒着的距离、朝向、视线）用原版 <c>NAI.getSeachPrPow</c>，所以己方魔物和原版敌人一样要“看见”才会开打。
    /// </summary>
    internal static M2Attackable? FindHostileTarget(NelEnemy En, float fix_awake_length)
    {
        Map2d? mp = En.Mp;
        NAI? ai = En.getAI();
        if (mp == null || ai == null) return null;
        string self = Of(En);
        M2Attackable? current = ai.AimPr;
        bool keepCurrent = current != null && !current.destructed && RelationOf(self, Of(current)) == AIFactionRelation.Hostile;
        // 原版：感知距离为 0 时不重新找，沿用当前目标。当前目标不敌对（比如生成时默认指向玩家）就当没有。
        if (ai.awake_length == 0f) return keepCurrent ? current : null;

        M2Attackable? best = null;
        float bestPow = 1000f;
        int count = mp.count_movers;
        for (int i = 0; i < count; i++)
        {
            M2Mover? mv = mp.getMv(i);
            if (mv == null || ReferenceEquals(mv, En) || mv is not M2Attackable target || target.destructed) continue;
            if (RelationOf(self, Of(target)) != AIFactionRelation.Hostile) continue;
            float pow = NAI.getSeachPrPow(En, target, fix_awake_length);
            if (pow < bestPow)
            {
                bestPow = pow;
                best = target;
            }
        }
        if (best != null) return best;
        // 原版：谁都没感知到时，事件敌人或战斗区域已封边的保持原目标，否则放弃（敌人回去睡）。
        if (!En.event_enemy_flag && !ai.is_active_border) return null;
        return keepCurrent ? current : null;
    }

    /// <summary>
    /// 射线否决：攻击方与目标至少一方有阵营覆盖，且两者关系不是 Hostile 时为真。只能去掉命中，不能加命中。
    /// 同为原版侧（都没有覆盖）的两方不受影响。
    /// </summary>
    internal static bool Vetoes(M2Mover? caster, M2Attackable target)
    {
        if (entries.Count == 0 || caster == null || ReferenceEquals(caster, target)) return false;
        bool casterOverridden = TryGetFaction(caster, out _);
        bool targetOverridden = TryGetFaction(target, out _);
        if (!casterOverridden && !targetOverridden) return false;
        return RelationOf(Of(caster), Of(target)) != AIFactionRelation.Hostile;
    }

    /// <summary>
    /// 阵营对应的两位：PR（bit 1）当且仅当对敌人侧敌对，EN（bit 2）当且仅当对玩家侧敌对。
    /// 作为被打类型（getHitType）时表示被哪一侧的射线命中；作为攻击方的 mg_hit 时表示它的射线打哪一侧。
    /// </summary>
    internal static int SideBits(string faction)
    {
        int bits = 0;
        if (RelationOf(faction, Enemy) == AIFactionRelation.Hostile) bits |= (int)HITTYPE.PR;
        if (RelationOf(faction, Player) == AIFactionRelation.Hostile) bits |= (int)HITTYPE.EN;
        return bits;
    }

    /// <summary>
    /// 两个躯体的阵营敌对时为真，用于 AI 节点与 HitTarget 的判断。
    /// </summary>
    internal static bool IsHostile(M2Mover? from, M2Mover? to)
        => from != null && to != null && RelationOf(Of(from), Of(to)) == AIFactionRelation.Hostile;

    internal static Color32 Tinted(Color32 c, Color t)
        => new Color32(MulByte(c.r, t.r), MulByte(c.g, t.g), MulByte(c.b, t.b), MulByte(c.a, t.a));

    static byte MulByte(byte v, float f) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * f), 0, 255);

    sealed class MoverComparer : IEqualityComparer<M2Mover>
    {
        public bool Equals(M2Mover? x, M2Mover? y) => ReferenceEquals(x, y);
        public int GetHashCode(M2Mover obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
    }
}
