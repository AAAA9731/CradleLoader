#nullable enable
using m2d;
using UnityEngine;

namespace CradleLoader.AI;

internal sealed class CustomNpcProvider : INpcBodyProvider
{
    public bool CanSpawn(string definitionId) => definitionId == BuiltInNpcIds.CustomBasic;

    public NpcSpawnResult? Spawn(NpcSpawnRequest request, Vector2 position)
    {
        Map2d? map = M2DBase.Instance?.curMap;
        if (map == null) return null;
        string nativeKey = request.InstanceKey ?? $"cl_npc_{position.x:0.##}_{position.y:0.##}";
        CLNpcBody body = map.createMover<CLNpcBody>(nativeKey, position.x, position.y);
        body.appear(map);
        map.assignMover(body);
        M2Attackable character = body;
        return new NpcSpawnResult(character, body.destruct,
            visible => NpcBodyVisibility.Set(body, visible), defaultFaction: "neutral");
    }
}

/// <summary>Body of the built-in custom.basic: a box marker that can cast magic (<see cref="CLCasterBody"/>).</summary>
internal sealed class CLNpcBody : CLCasterBody
{
    static Sprite? markerSprite;

    public override bool isDamagingOrKo() => !is_alive;
    public override HITTYPE getHitType(M2Ray ray) => HITTYPE.NONE;

    public override void appear(Map2d map)
    {
        maxhp = 100;
        maxmp = 100;
        sizex = 0.25f;
        sizey = 0.5f;
        base.appear(map);
        floating = false;
        carryable_other_object = false;
        var renderer = gameObject.GetComponent<SpriteRenderer>() ?? gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = markerSprite ??= CreateMarkerSprite();
        renderer.color = new Color(0.2f, 0.85f, 1f, 0.9f);
    }

    static Sprite CreateMarkerSprite()
    {
        var texture = new Texture2D(32, 64, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            name = "CradleLoader.AI.CustomNpcMarker",
        };
        var pixels = new Color[32 * 64];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, 32, 64), new Vector2(0.5f, 1f), 64f);
    }
}
