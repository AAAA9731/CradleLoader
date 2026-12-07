#nullable enable
namespace CradleLoader.AI;

/// <summary>两个阵营之间的关系。<see cref="Hostile"/> 的双方才会互相选为目标、互相命中。</summary>
public enum AIFactionRelation
{
    /// <summary>敌对：互相选为目标、互相命中。</summary>
    Hostile,
    /// <summary>中立：互不攻击。</summary>
    Neutral,
    /// <summary>友好：同一阵营固定为它。</summary>
    Friendly,
}
