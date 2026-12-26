using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>What it takes to make a building Bigger in a Match mode, once for each building, and what that does.</summary>
public sealed record BiggerRecord
{
    /// <summary>What its input and output are multiplied by.</summary>
    public int Times { get; init; }

    /// <summary>The Credits it costs, the same for every building.</summary>
    public int Credits { get; init; }

    /// <summary>The Goods it costs, as a share of what the building itself cost, in thousandths.</summary>
    public int CostPerMille { get; init; }

    /// <summary>How long the building is closed for it, in seconds.</summary>
    public int Seconds { get; init; }

    /// <summary>What the places of its crew are multiplied by; each of them then does as much less, so that it takes the whole crew for the full speed.</summary>
    public int CrewTimes { get; init; } = 1;

    /// <summary>What the power it uses is multiplied by where the Match mode has any, which it does nothing without then; 0 when it needs none.</summary>
    public int PowerTimes { get; init; }

    /// <summary>The Goods it costs for <paramref name="building"/>, each rounded down.</summary>
    public GoodAmounts GoodsFor(BuildingRecord building) => UpgradePrice.ShareOf(building, CostPerMille);
}
