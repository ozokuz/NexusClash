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

    internal MapGeneration.MiddleRoomRules ExchangeRoom => new(ExchangeCells, ExchangeClearCells);

    /// <summary>The rules for Claims, stakes and Charters; null when Sides may build wherever there is room.</summary>
    public LandRecord? Land { get; init; }

    /// <summary>What Goods cost on their way to the Stockpile; needed by <see cref="Goods.LogisticsKind.FreightedStockpile"/> and by nothing else.</summary>
    public FreightRecord? Freight { get; init; }

    /// <summary>What counts towards a Side's Worth; null in a mode without it.</summary>
    public WorthRecord? Worth { get; init; }

    /// <summary>The rules for Debt; null when only what a Side can't help takes it below zero.</summary>
    public DebtRecord? Debt { get; init; }

    /// <summary>What buildings that touch do to each other; null when nothing.</summary>
    public NeighbourhoodRecord? Neighbourhood { get; init; }

    /// <summary>What making a building Bigger takes; null when nobody can.</summary>
    public BiggerRecord? Bigger { get; init; }

    /// <summary>What Shares cost and pay; null in a mode without them.</summary>
    public ShareRecord? Shares { get; init; }

    /// <summary>How a Side is bought out and when the match closes, which a mode won by buyouts needs; null in any other.</summary>
    public BuyoutRecord? Buyouts { get; init; }

    /// <summary>How many times a second a Side's automatic lines may trade.</summary>
    public int LineTradesPerSecond { get; init; }

    /// <summary>The most pieces one line trades each time.</summary>
    public int LineTradeAmount { get; init; }

    /// <summary>How long from one remembered price of a Good to the next, in seconds.</summary>
    public int PriceSampleSeconds { get; init; }

    /// <summary>How many past prices of each Good are remembered.</summary>
    public int PriceSamples { get; init; }

    /// <summary>The least pieces traded at once that the ticker reports.</summary>
    public int LargeTrade { get; init; }

    /// <summary>How many entries the ticker holds; the oldest make way for new ones.</summary>
    public int TickerLength { get; init; }

    /// <summary>The contract board; null when there is none.</summary>
    public ContractsRecord? Contracts { get; init; }

    /// <summary>The Traders; null when none come.</summary>
    public TradersRecord? Traders { get; init; }

    /// <summary>What Heroes cost and count for; null when they are as in any other mode.</summary>
    public HeroRulesRecord? Heroes { get; init; }

    /// <summary>What partners on a Team can do for each other; null for a mode in which they share nothing.</summary>
    public PartnersRecord? Partners { get; init; }

    /// <summary>What a Broker's Office does; null when there are none.</summary>
    public BrokerageRecord? Brokerage { get; init; }

    /// <summary>The Back Market and the Schemes it sells; null when there are none.</summary>
    public SchemesRecord? Schemes { get; init; }

    /// <summary>The Auction House and the Patents it sells; null when there is none.</summary>
    public PatentsRecord? Patents { get; init; }

    /// <summary>The rules for the shocks of the world; null when none come.</summary>
    public ShocksRecord? Shocks { get; init; }

    /// <summary>The card <paramref name="id"/>, wherever it comes from; null when there is none. The one place that knows every catalogue of a mode; the cards of a world's shocks are with its Environment.</summary>
    public CardRecord? FindCard(DefinitionId id) => Schemes?.Find(id)?.Card ?? Patents?.Find(id) ?? (Shocks?.Cover.Id == id ? Shocks.Cover : null);
}
