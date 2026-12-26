using System.Collections.Generic;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>How production goes beyond its recipes in a Match mode with trays: long shifts, Tools, the two upgrades and what waste does when it burns.</summary>
public sealed record WorkshopsRecord
{
    /// <summary>What a long shift multiplies the speed of a building with a crew by.</summary>
    public float LongShiftSpeed { get; init; } = 1f;

    /// <summary>The Good that makes a factory faster while it lies in its In-tray; null when none does.</summary>
    public DefinitionId? Tools { get; init; }

    /// <summary>What they multiply its speed by.</summary>
    public float ToolsSpeed { get; init; } = 1f;

    /// <summary>For how many batches one of them lasts.</summary>
    public int BatchesPerTools { get; init; }

    /// <summary>How many wait in the In-tray besides the one in use.</summary>
    public int ToolsKept { get; init; }

    /// <summary>What it takes to make a factory Bigger; null when nobody can.</summary>
    public BiggerRecord? Bigger { get; init; }

    /// <summary>What it takes to make a factory Cleaner, which it is in place of Bigger; null when nobody can.</summary>
    public CleanerRecord? Cleaner { get; init; }

    /// <summary>The waste that burns down with what stands beside it when its heap is destroyed; null for none.</summary>
    public DefinitionId? BurningWaste { get; init; }

    /// <summary>How far from the edge of its heap that fire hurts, in metres.</summary>
    public float FireRadius { get; init; }

    /// <summary>What the fire of a full heap does; one half full does half of it.</summary>
    public int FireDamage { get; init; }
}

/// <summary>What it takes to make a factory Cleaner, once: it makes no waste then and burns less fuel.</summary>
public sealed record CleanerRecord
{
    /// <summary>The Goods it costs, as a share of what the building itself cost, in thousandths.</summary>
    public int CostPerMille { get; init; }

    /// <summary>How long the building is closed for it, in seconds.</summary>
    public int Seconds { get; init; }

    /// <summary>In every how many batches it needs one fuel less.</summary>
    public int FuelSavedEvery { get; init; }

    /// <summary>The Goods it costs for <paramref name="building"/>, each rounded down.</summary>
    public GoodAmounts GoodsFor(BuildingRecord building) => UpgradePrice.ShareOf(building, CostPerMille);
}

/// <summary>What an upgrade costs: a share of the building.</summary>
internal static class UpgradePrice
{
    /// <summary><paramref name="perMille"/> thousandths of what <paramref name="building"/> cost, each Good rounded down.</summary>
    public static GoodAmounts ShareOf(BuildingRecord building, int perMille)
    {
        System.ArgumentNullException.ThrowIfNull(building);
        List<GoodAmount> cost = new(building.Cost.Count);
        foreach (GoodAmount amount in building.Cost)
        {
            cost.Add(amount with { Amount = (int)((long)amount.Amount * perMille / 1000) });
        }

        return [.. cost];
    }
}
