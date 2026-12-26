namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What makes a building work in a way of its own, such as a pit under an empty Deposit. It belongs to the building and not to the technology that opens it, so a Faction can have
/// such a building without any research. Each part is null for a building without it.
/// </summary>
public sealed record KnowHowRecord
{
    public PitRecord? Pit { get; init; }
}

/// <summary>
/// A pit goes on where a Deposit is used up: it stands over an empty one, and each of its recipes is for one Good of those (<see cref="FactoryRecipeRecord.OnDeposit"/>).
/// It needs props in its In-tray or in use from the first that came on. Without any it shakes, and then it falls in and nobody can dig there again.
/// </summary>
/// <param name="Props">The Good that holds the roof up, which each of its recipes takes some of.</param>
/// <param name="FallsInAfterSeconds">How long it stands without any.</param>
public sealed record PitRecord(DefinitionId Props, int FallsInAfterSeconds);
