using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>Something each Unit of a Faction wants again and again in a Match mode with people (<see cref="PeopleRecord"/>). A Faction that lacks a kind never hears of it.</summary>
/// <param name="Choices">What does for one Unit once: any one of these, the best first.</param>
public sealed record NeedRecord(NeedKind Kind, ValueList<GoodAmount> Choices);

/// <summary>What a Unit may want. Append only.</summary>
public enum NeedKind : byte
{
    None = 0,

    /// <summary>A meal.</summary>
    Food = 1,
}
