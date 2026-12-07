#nullable enable
using System;
using System.Collections.Generic;
using CradleLoader.Res.Pxls;

namespace CradleLoader.AI.Registration;

/// <summary>Which side a <c>.cnpc</c> body counts as in vanilla ray hit checks; the <c>HitType</c> attribute of the <c>.cnpc</c>.</summary>
public enum CnpcHitType
{
    /// <summary>Not hit by any attack (the game's <c>HITTYPE.NONE</c>).</summary>
    None,
    /// <summary>Treated as the player side (the game's <c>HITTYPE.PR</c>).</summary>
    Player,
    /// <summary>Treated as an enemy (the game's <c>HITTYPE.EN</c>).</summary>
    Enemy,
}

/// <summary>A <c>.cnpc</c> NPC definition, built by the registration code CradleToolkit generates and registered through <see cref="CnpcRegistrationContext.Register"/>.</summary>
public sealed class CnpcDefinition
{
    /// <summary>Creates a definition; throws <see cref="ArgumentException"/> or <see cref="ArgumentOutOfRangeException"/> if an argument is invalid.</summary>
    public CnpcDefinition(string id, string initialPose, float width, float height, int maxHp, int maxMp,
        CnpcHitType hitType = CnpcHitType.None, string? faction = null, string? defaultBehavior = null)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("NPC id is required.", nameof(id));
        if (string.IsNullOrWhiteSpace(initialPose)) throw new ArgumentException("Initial pose is required.", nameof(initialPose));
        if (width <= 0 || height <= 0 || float.IsNaN(width) || float.IsNaN(height) || float.IsInfinity(width) || float.IsInfinity(height))
            throw new ArgumentOutOfRangeException(nameof(width), "NPC dimensions must be finite positive numbers.");
        if (maxHp <= 0 || maxMp < 0) throw new ArgumentOutOfRangeException(nameof(maxHp));
        if (!Enum.IsDefined(typeof(CnpcHitType), hitType)) throw new ArgumentOutOfRangeException(nameof(hitType));
        Id = id;
        InitialPose = initialPose;
        Width = width;
        Height = height;
        MaxHp = maxHp;
        MaxMp = maxMp;
        HitType = hitType;
        Faction = faction;
        DefaultBehavior = defaultBehavior;
    }

    /// <summary>Definition id, the <c>Id</c> of the <c>.cnpc</c>; used as <c>definitionId</c> when spawning.</summary>
    public string Id { get; }
    /// <summary>Name of the initial pose after spawning, the <c>InitialPose</c> of the <c>.cnpc</c>.</summary>
    public string InitialPose { get; }
    /// <summary>Width in tiles, the <c>Width</c> of the <c>.cnpc</c>; the body's vanilla <c>sizex</c> is half of it.</summary>
    public float Width { get; }
    /// <summary>Height in tiles, the <c>Height</c> of the <c>.cnpc</c>; the body's vanilla <c>sizey</c> is half of it.</summary>
    public float Height { get; }
    /// <summary>Max HP, greater than 0, the <c>MaxHp</c> of the <c>.cnpc</c>.</summary>
    public int MaxHp { get; }
    /// <summary>Max MP, not less than 0, the <c>MaxMp</c> of the <c>.cnpc</c>.</summary>
    public int MaxMp { get; }
    /// <summary>Which side hit checks treat it as, the <c>HitType</c> of the <c>.cnpc</c>.</summary>
    public CnpcHitType HitType { get; }
    /// <summary>Default faction id, the <c>Faction</c> of the <c>.cnpc</c>; a faction given in the spawn request takes priority.</summary>
    public string? Faction { get; }
    /// <summary>Id of the behavior attached automatically after spawning, the <c>DefaultBehavior</c> of the <c>.cnpc</c>; a behavior given in the spawn request takes priority.</summary>
    public string? DefaultBehavior { get; }
}

/// <summary>Put on a class that implements <see cref="ICnpcRegistrar"/>; at load time CradleLoader creates it and calls <see cref="ICnpcRegistrar.Register"/>.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class CnpcAutoRegistrationAttribute : Attribute { }

/// <summary>Entry point for registering <c>.cnpc</c> definitions; implementing classes need <see cref="CnpcAutoRegistrationAttribute"/>.</summary>
public interface ICnpcRegistrar
{
    /// <summary>Hands this mod's definitions to <paramref name="context"/>.</summary>
    void Register(CnpcRegistrationContext context);
}

/// <summary>Registration context passed to <see cref="ICnpcRegistrar.Register"/>; collects the <c>.cnpc</c> definitions one mod submits.</summary>
public sealed class CnpcRegistrationContext
{
    readonly List<CnpcSubmission> submissions = new List<CnpcSubmission>();
    internal CnpcRegistrationContext(string owner) { Owner = owner; }
    /// <summary>Assembly name of the submitting mod, used in conflict errors.</summary>
    public string Owner { get; }

    /// <summary>Submits a definition and its character sprite; throws <see cref="ArgumentNullException"/> if any argument is <c>null</c>.</summary>
    public void Register(CnpcDefinition definition, Func<PxlsCharacterHandle> characterResource)
    {
        if (definition == null) throw new ArgumentNullException(nameof(definition));
        if (characterResource == null) throw new ArgumentNullException(nameof(characterResource));
        submissions.Add(new CnpcSubmission(definition, characterResource, Owner));
    }

    internal IReadOnlyList<CnpcSubmission> Submissions => submissions;
}

internal sealed class CnpcSubmission
{
    internal CnpcSubmission(CnpcDefinition definition, Func<PxlsCharacterHandle> resource, string owner)
    { Definition = definition; Resource = resource; Owner = owner; }
    internal CnpcDefinition Definition { get; }
    internal Func<PxlsCharacterHandle> Resource { get; }
    internal string Owner { get; }
}
