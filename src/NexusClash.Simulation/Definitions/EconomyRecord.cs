namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The economy of a Match mode: a Market at the Exchange and Credits for each Side. What a single Good costs is on its
/// <see cref="GoodRecord"/>, what a Side uses up on its <see cref="FactionRecord"/>.
/// </summary>
public sealed record EconomyRecord
{
    /// <summary>The Credits each Side starts with.</summary>
    public int OpeningCredits { get; init; }

    /// <summary>How many of each Good a Side's Stockpile holds without a Warehouse. What comes in beyond its room is sold in the same tick.</summary>
    public int StockpileRoom { get; init; }

    /// <summary>How long from one settlement to the next, in seconds: when Upkeep is paid.</summary>
    public int SettlementSeconds { get; init; }

    /// <summary>The share of every sale the Exchange keeps, in thousandths.</summary>
    public int SaleFeePerMille { get; init; }

    /// <summary>The share of its distance from normal that a Shelf drifts back between two settlements, in thousandths.</summary>
    public int ShelfDriftPerMille { get; init; }

    /// <summary>How many Build grid cells the Exchange covers along x and along z.</summary>
    public int ExchangeCells { get; init; }

    /// <summary>How many cells of open, level ground the Exchange leaves free all round it, so that it never closes a way.</summary>
    public int ExchangeClearCells { get; init; }

    /// <summary>The rules for Claims, stakes and Charters; null when Sides may build wherever there is room.</summary>
    public LandRecord? Land { get; init; }

    /// <summary>What Goods cost on their way to the Stockpile; needed by <see cref="Goods.LogisticsKind.FreightedStockpile"/> and by nothing else.</summary>
    public FreightRecord? Freight { get; init; }
}
