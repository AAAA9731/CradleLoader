#nullable enable
namespace CradleLoader.AI;

/// <summary>Relation between two factions. Only two <see cref="Hostile"/> parties target and hit each other.</summary>
public enum AIFactionRelation
{
    /// <summary>Hostile: target and hit each other.</summary>
    Hostile,
    /// <summary>Neutral: do not attack each other.</summary>
    Neutral,
    /// <summary>Friendly: always the relation within one faction.</summary>
    Friendly,
}
