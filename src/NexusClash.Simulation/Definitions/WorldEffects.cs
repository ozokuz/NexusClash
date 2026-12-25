namespace NexusClash.Simulation.Definitions;

/// <summary>
/// Every building that gathers or makes one of <paramref name="Goods"/> works at <paramref name="PerMille"/> thousandths of its speed, whoever has it: a Resource Station by what it gathers, a factory by what its
/// recipe is for. At 0 they stand still and keep what they were making. It asks for no place, so it is as hard on one Seat as on another.
/// </summary>
public sealed record SlowSources(ValueList<DefinitionId> Goods, int PerMille) : CardEffect;

/// <summary>The building works on at its usual speed whatever a card on the whole world would do to it.</summary>
public sealed record WorkThroughShocks : CardEffect;
