using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Views;

/// <summary>The public side of a match's economy: the same for every viewer, and naming no Side.</summary>
/// <param name="Goods">Every Good on the Market, in the match's Good order.</param>
/// <param name="SecondsToSettlement">How long until every Side pays its Upkeep again.</param>
/// <param name="Exchange">Where the Exchange stands; null on a Map without room for it.</param>
public sealed record MarketView(ValueList<MarketGoodView> Goods, float SecondsToSettlement, Exchange? Exchange);

/// <summary>One Good on the Market.</summary>
/// <param name="Price">What the next one bought costs; the next one sold brings a little less.</param>
/// <param name="Shelf">How many the Exchange has.</param>
public sealed record MarketGoodView(DefinitionId Good, Credits Price, int Shelf);

/// <summary>One Side's books, for itself and Spectators.</summary>
/// <param name="Credits">Its Credits, below zero when Upkeep took more than it had.</param>
/// <param name="Upkeep">What it would use up if the settlement came now.</param>
public sealed record SideBooksView(Credits Credits, GoodAmounts Upkeep);
