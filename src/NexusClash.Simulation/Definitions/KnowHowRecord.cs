using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What makes a building work in a way of its own, such as a pit under an empty Deposit. It belongs to the building and not to the technology that opens it, so a Faction can have
/// such a building without any research. Each part is null for a building without it.
/// </summary>
public sealed record KnowHowRecord
{
    public PitRecord? Pit { get; init; }

    public FurnaceRecord? Furnace { get; init; }

    public RockChargeRecord? RockCharge { get; init; }

    public LinkRecord? Link { get; init; }
}

/// <summary>
/// A pit goes on where a Deposit is used up: it stands over an empty one, and each of its recipes is for one Good of those (<see cref="FactoryRecipeRecord.OnDeposit"/>).
/// It needs props in its In-tray or in use from the first that came on. Without any it shakes, and then it falls in and nobody can dig there again.
/// </summary>
/// <param name="Props">The Good that holds the roof up, which each of its recipes takes some of.</param>
/// <param name="FallsInAfterSeconds">How long it stands without any.</param>
public sealed record PitRecord(DefinitionId Props, int FallsInAfterSeconds);

/// <summary>
/// A furnace that may never go cold. From its first batch on it needs the fuel of its recipe in its In-tray or in use. Without any it cracks and is lost. A fire with fuel but nothing to melt waits,
/// and burns none.
/// </summary>
/// <param name="CracksAfterSeconds">How long it stays warm without any.</param>
public sealed record FurnaceRecord(int CracksAfterSeconds);

/// <summary>
/// A charge is set beside a rock and goes off as soon as it is finished: the rock is gone for good, and where it stood lies a pile. A rock is an Obstacle no longer than
/// <paramref name="LargestRock"/>; the ridges that part a Map are longer, and nothing moves them or a Cliff.
/// </summary>
/// <param name="Reach">How far from the rock it may lie, in metres.</param>
/// <param name="LargestRock">The longest side of what it can blow up, in metres.</param>
/// <param name="Powders">What it is made of: one of these, the first that the Side has enough of (<see cref="Buildings.BuildBill"/>). A match has those whose Good it has.</param>
/// <param name="Leaves">What the pile is made of. It is left out of a match without that Good.</param>
public sealed record RockChargeRecord(float Reach, float LargestRock, GoodAmounts Powders, GoodAmount Leaves);
