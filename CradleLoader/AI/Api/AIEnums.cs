#nullable enable
namespace CradleLoader.AI;

/// <summary>两个阵营之间的关系。<see cref="Hostile"/> 的双方才会互相选为目标、互相命中。</summary>
public enum AIFactionRelation
{
    Hostile,
    Neutral,
    Friendly,
}
