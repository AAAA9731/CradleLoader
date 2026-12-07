#nullable enable
using System;
using System.Collections.Generic;
using CradleLoader.API;
using m2d;
using nel;
using UnityEngine;

namespace CradleLoader.AI;

/// <summary>
/// Faction table, per-body faction overrides and recoloring. Factions decide hostility and also affect vanilla hits: the PR and EN bits of HITTYPE are converted from the faction by <see cref="SideBits"/>,
/// and vetoing vanilla rays is handled by <see cref="Vetoes"/>.
/// </summary>
internal static class AiFactions
{
    internal const string Player = "player";
    internal const string Enemy = "enemy";
    internal const string Neutral = "neutral";

    /// <summary>
    /// Override entry: removed when faction, body tint, aura color and vanilla search delegate are all empty. Entries with a null <see cref="Map"/> (the player, who exists across maps) are removed only when the body is destructed;
    /// others when their map closes. <see cref="OriginalSearch"/> keeps the vanilla FD_SearchPlayer while a faction override is in place and is restored when the override is cleared.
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

    /// <summary>Default tint of allied monsters (light blue). Multiplied with the vanilla vertex color.</summary>
    internal static Color DefaultTint = new Color(0.6f, 0.85f, 1f, 1f);

    /// <summary>
    /// Default aura color of allied monsters (blue). The vanilla aura is red (<c>EnemyMeshDrawer.border_color_default</c>).
    /// </summary>
    internal static Color DefaultAura = new Color(0.25f, 0.6f, 1f, 1f);

    internal static IReadOnlyList<string> Defined => defined;

    /// <summary>True while any body has an override (faction, tint, aura or vanilla search delegate); hot paths return early on it.</summary>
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

    /// <summary>Faction id format: 1-64 of a-z, 0-9, '_' or '.'. Does not check whether it has been <see cref="Define"/>d.</summary>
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

    /// <summary>Relation of two factions not changed by <see cref="SetRelation"/>: player and enemy are hostile, everything else neutral.</summary>
    static AIFactionRelation DefaultRelation(string a, string b)
        => (a == Player && b == Enemy) || (a == Enemy && b == Player) ? AIFactionRelation.Hostile : AIFactionRelation.Neutral;

    static (string, string) Key(string a, string b)
        => string.CompareOrdinal(a, b) <= 0 ? (a, b) : (b, a);

    /// <summary>Relations currently not at their default, for the debug panel.</summary>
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
    /// A body's faction: override &gt; default faction given at spawn (<see cref="AINpc.DefaultFaction"/>) &gt; player side (<see cref="M2AttackableP"/>) = player
    /// &gt; vanilla enemy (<see cref="NelEnemy"/>) = enemy &gt; neutral.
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
    /// Whether <paramref name="map"/> has non-player bodies with a faction override that are hostile to the enemy side (such as allied monsters).
    /// Vanilla enemy rays have only the PR bit and cannot hit such bodies (the PR branch only accepts <see cref="M2AttackableP"/>), so the EN bit is added temporarily; see AIFactionPatches.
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

    /// <summary>Gets only the overridden faction; returns false if there is no override or it is no longer valid.</summary>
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

    /// <summary>Aura color; <paramref name="aura"/> null restores the vanilla one. Takes effect the next time the aura is drawn.</summary>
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

    /// <summary>Recolors; <paramref name="tint"/> null or white clears it. Sets need_fine_mesh on vanilla enemies so the mesh is rebuilt on the next draw.</summary>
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

    /// <summary>The player (<see cref="M2MoverPr"/>) exists across maps, so its override is not removed when its map closes.</summary>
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
    /// The NAI search delegate of vanilla enemies: with a faction override it is replaced by <see cref="FindHostileTarget"/>, and the delegate before the first replacement is stored in <see cref="Entry.OriginalSearch"/>;
    /// clearing the override restores it, or <c>SearchPlayerDefault</c> if none was stored (vanilla NAI also sets that when FD_SearchPlayer is null).
    /// NAI is created only in <c>NelEnemy.appear</c>; calls before that have no effect.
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
    /// Search used by enemies with a faction override: follows the game's <c>NAI.SearchPlayerDefaultS</c>, but candidates are every body on the field hostile to it instead of the player side.
    /// Perception (awake distance, facing, line of sight) uses the game's <c>NAI.getSeachPrPow</c>, so allied monsters, like vanilla enemies, only attack after "seeing" a target.
    /// </summary>
    internal static M2Attackable? FindHostileTarget(NelEnemy En, float fix_awake_length)
    {
        Map2d? mp = En.Mp;
        NAI? ai = En.getAI();
        if (mp == null || ai == null) return null;
        string self = Of(En);
        M2Attackable? current = ai.AimPr;
        bool keepCurrent = current != null && !current.destructed && RelationOf(self, Of(current)) == AIFactionRelation.Hostile;
        // Vanilla: with perception distance 0 it does not search again and keeps the current target. A current target that is not hostile (such as the player by default at spawn) counts as none.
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
        // Vanilla: when nothing is perceived, event enemies or ones in a sealed battle area keep their target; otherwise they give up (the enemy goes back to sleep).
        if (!En.event_enemy_flag && !ai.is_active_border) return null;
        return keepCurrent ? current : null;
    }

    /// <summary>
    /// Ray veto: true when at least one of attacker and target has a faction override and their relation is not Hostile. It can only remove hits, never add them.
    /// Two vanilla-side parties (neither with an override) are unaffected.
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
    /// The two bits of a faction: PR (bit 1) iff hostile to the enemy side, EN (bit 2) iff hostile to the player side.
    /// As a hit type (getHitType) they say which side's rays hit it; as an attacker's mg_hit they say which side its rays hit.
    /// </summary>
    internal static int SideBits(string faction)
    {
        int bits = 0;
        if (RelationOf(faction, Enemy) == AIFactionRelation.Hostile) bits |= (int)HITTYPE.PR;
        if (RelationOf(faction, Player) == AIFactionRelation.Hostile) bits |= (int)HITTYPE.EN;
        return bits;
    }

    /// <summary>
    /// True when the factions of two bodies are hostile; used by AI nodes and the HitTarget check.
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
