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

    /// <summary>The contracts that will be on the board next, for a viewer that hears of them before everybody does.</summary>
    public ValueList<ComingContract> ComingContracts { get; init; } = [];

    /// <summary>Where Traders can land.</summary>
    public ValueList<Landing> Landings { get; init; } = [];

    /// <summary>The Trader announced or landed; null while there is none.</summary>
    public TraderVisit? Trader { get; init; }

    /// <summary>How many each Side has sent to it, there or on their way, in Seat order; a Hero counts for more. Only Sides that sent somebody are in it.</summary>
    public ValueList<RaceCount> SentToTrader { get; init; } = [];
}

/// <summary>As how many Workers those count that <paramref name="Side"/> sent to a race.</summary>
public readonly record struct RaceCount(SideId Side, int Sent);

/// <summary>One Good on the Market.</summary>
/// <param name="Price">What the next one bought costs; the next one sold brings a little less.</param>
/// <param name="Shelf">How many the Exchange has to sell.</param>
public sealed record MarketGoodView(DefinitionId Good, Credits Price, int Shelf)
{
    /// <summary>How many more its price goes by, because they are only lent.</summary>
    public int Lent { get; init; }

    /// <summary>What a trade is priced by.</summary>
    public int PricedShelf => Shelf + Lent;

    /// <summary>Its past prices, oldest first, one for each <see cref="EconomyRecord.PriceSampleSeconds"/>. It is short until the match is old enough.</summary>
    public ValueList<Credits> History { get; init; } = [];
}

/// <summary>The <paramref name="Amount"/> pieces of a Good that a Side didn't make itself. A card that delays its sales does nothing for them.</summary>
/// <param name="Brings">What selling the first one, two and so on brings, after the fee, when a card had to do with their price; empty while they bring what the price comes to.</param>
public sealed record BoughtSale(DefinitionId Good, int Amount, ValueList<Credits> Brings);

/// <summary>One Side's books, for itself and Spectators.</summary>
/// <param name="Credits">Its Credits, below zero when it is in Debt.</param>
/// <param name="Upkeep">What it would use up if the settlement came now.</param>
/// <param name="DebtLimit">How far below zero it may go by buying now; zero in a Match mode without Debt.</param>
public sealed record SideBooksView(Credits Credits, GoodAmounts Upkeep, Credits DebtLimit)
{
    /// <summary>What it bid for the lot it leads, which is spoken for until the lot is sold or somebody bids more.</summary>
    public Credits Bid { get; init; }

    /// <summary>Those of its Goods that it didn't make itself and that bring something else than what it made: it sells them first.</summary>
    public ValueList<BoughtSale> Bought { get; init; } = [];

    /// <summary>The most it can pay for something now, on Debt if need be.</summary>
    public Credits SpendingRoom => Credits - Bid + DebtLimit;

    /// <summary>True when it owes all it may, or more: it can buy nothing by hand and sells part of what comes in.</summary>
    public bool IsAtDebtLimit => Credits < default(Credits) && SpendingRoom <= default(Credits);
}
