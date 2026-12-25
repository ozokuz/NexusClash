using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Views;

/// <summary>The public side of a match's economy: the same for every viewer but for the names on the ticker, which hold only what that viewer may know.</summary>
/// <param name="Goods">Every Good on the Market, in the match's Good order.</param>
/// <param name="SecondsToSettlement">How long until every Side pays its Upkeep again.</param>
/// <param name="Exchange">Where the Exchange stands; null on a Map without room for it.</param>
public sealed record MarketView(ValueList<MarketGoodView> Goods, float SecondsToSettlement, Exchange? Exchange)
{
    /// <summary>The newest large trades and other news, oldest first.</summary>
    public ValueList<TickerEntry> Ticker { get; init; } = [];

    /// <summary>The contracts on the board, open and signed; empty while there are none.</summary>
    public ValueList<Contract> Contracts { get; init; } = [];

    /// <summary>Where Traders can land.</summary>
    public ValueList<Landing> Landings { get; init; } = [];

    /// <summary>The Trader announced or landed; null while there is none.</summary>
    public TraderVisit? Trader { get; init; }
}

/// <summary>One Good on the Market.</summary>
/// <param name="Price">What the next one bought costs; the next one sold brings a little less.</param>
/// <param name="Shelf">How many the Exchange has.</param>
public sealed record MarketGoodView(DefinitionId Good, Credits Price, int Shelf)
{
    /// <summary>Its past prices, oldest first, one for each <see cref="EconomyRecord.PriceSampleSeconds"/>. It is short until the match is old enough.</summary>
    public ValueList<Credits> History { get; init; } = [];
}

/// <summary>One Side's books, for itself and Spectators.</summary>
/// <param name="Credits">Its Credits, below zero when Upkeep took more than it had.</param>
/// <param name="Upkeep">What it would use up if the settlement came now.</param>
public sealed record SideBooksView(Credits Credits, GoodAmounts Upkeep);
