#nullable enable
using System;
using System.Collections.Generic;
using CradleLoader.Res.Pxls;

namespace CradleLoader.AI.Registration;

/// <summary><c>.cnpc</c> 躯体在原版射线命中判定里算哪一方，对应 <c>.cnpc</c> 的 <c>HitType</c> 属性。</summary>
public enum CnpcHitType
{
    /// <summary>不被任何攻击命中（原版 <c>HITTYPE.NONE</c>）。</summary>
    None,
    /// <summary>视同玩家侧（原版 <c>HITTYPE.PR</c>）。</summary>
    Player,
    /// <summary>视同敌人（原版 <c>HITTYPE.EN</c>）。</summary>
    Enemy,
}

/// <summary>一个 <c>.cnpc</c> NPC 定义，由 CradleToolkit 生成的注册代码构造，经 <see cref="CnpcRegistrationContext.Register"/> 登记。</summary>
public sealed class CnpcDefinition
{
    /// <summary>创建定义；参数不合法时抛 <see cref="ArgumentException"/> 或 <see cref="ArgumentOutOfRangeException"/>。</summary>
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

    /// <summary>定义 id，对应 <c>.cnpc</c> 的 <c>Id</c>；生成时作为 <c>definitionId</c> 使用。</summary>
    public string Id { get; }
    /// <summary>生成后的初始姿势名，对应 <c>.cnpc</c> 的 <c>InitialPose</c>。</summary>
    public string InitialPose { get; }
    /// <summary>宽，单位格，对应 <c>.cnpc</c> 的 <c>Width</c>；躯体的原版 <c>sizex</c> 取它的一半。</summary>
    public float Width { get; }
    /// <summary>高，单位格，对应 <c>.cnpc</c> 的 <c>Height</c>；躯体的原版 <c>sizey</c> 取它的一半。</summary>
    public float Height { get; }
    /// <summary>体力上限，大于 0，对应 <c>.cnpc</c> 的 <c>MaxHp</c>。</summary>
    public int MaxHp { get; }
    /// <summary>魔力上限，不小于 0，对应 <c>.cnpc</c> 的 <c>MaxMp</c>。</summary>
    public int MaxMp { get; }
    /// <summary>命中判定算哪一方，对应 <c>.cnpc</c> 的 <c>HitType</c>。</summary>
    public CnpcHitType HitType { get; }
    /// <summary>默认阵营 id，对应 <c>.cnpc</c> 的 <c>Faction</c>；生成请求指定的阵营优先。</summary>
    public string? Faction { get; }
    /// <summary>生成后自动挂上的行为 id，对应 <c>.cnpc</c> 的 <c>DefaultBehavior</c>；生成请求指定的行为优先。</summary>
    public string? DefaultBehavior { get; }
}

/// <summary>标在实现了 <see cref="ICnpcRegistrar"/> 的类上，加载时 CradleLoader 自动创建它并调 <see cref="ICnpcRegistrar.Register"/>。</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class CnpcAutoRegistrationAttribute : Attribute { }

/// <summary>登记 <c>.cnpc</c> 定义的入口；实现类要标 <see cref="CnpcAutoRegistrationAttribute"/>。</summary>
public interface ICnpcRegistrar
{
    /// <summary>把本模组的定义交给 <paramref name="context"/>。</summary>
    void Register(CnpcRegistrationContext context);
}

/// <summary>传给 <see cref="ICnpcRegistrar.Register"/> 的登记上下文，收集一个模组提交的 <c>.cnpc</c> 定义。</summary>
public sealed class CnpcRegistrationContext
{
    readonly List<CnpcSubmission> submissions = new List<CnpcSubmission>();
    internal CnpcRegistrationContext(string owner) { Owner = owner; }
    /// <summary>提交方模组的程序集名，用于冲突报错。</summary>
    public string Owner { get; }

    /// <summary>提交一个定义和它的角色贴图；任一参数为 <c>null</c> 时抛 <see cref="ArgumentNullException"/>。</summary>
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
