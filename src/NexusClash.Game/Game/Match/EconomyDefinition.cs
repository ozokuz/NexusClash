using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored economy of a Match mode: the Market at the Exchange and what each Side starts with. <see cref="EconomyRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class EconomyDefinition : Resource
{
    /// <summary>The Credits each Side starts with.</summary>
    [Export] public int OpeningCredits { get; set; }

    /// <summary>How many of each Good a Side's Stockpile holds without a Warehouse; the rest is sold.</summary>
    [Export] public int StockpileRoom { get; set; }

    /// <summary>How long from one settlement to the next, in seconds: when Upkeep is paid.</summary>
    [Export] public int SettlementSeconds { get; set; }

    /// <summary>The share of every sale the Exchange keeps, in thousandths.</summary>
    [Export(PropertyHint.Range, "1,999,1")] public int SaleFeePerMille { get; set; }

    /// <summary>The share of its distance from normal that a Shelf drifts back between two settlements, in thousandths.</summary>
    [Export(PropertyHint.Range, "0,1000,1")] public int ShelfDriftPerMille { get; set; }

    /// <summary>How many Build grid cells the Exchange covers along each side.</summary>
    [Export] public int ExchangeCells { get; set; }

    /// <summary>How many cells round the Exchange must be open, level ground.</summary>
    [Export] public int ExchangeClearCells { get; set; }

    /// <summary>The rules for Claims; null for a mode where anybody builds anywhere.</summary>
    [Export] public LandDefinition? Land { get; set; }

    /// <summary>What Freight costs; needed by a mode whose logistics take it.</summary>
    [Export] public FreightDefinition? Freight { get; set; }

    /// <summary>What counts towards a Side's Worth; null for a mode without it.</summary>
    [Export] public WorthDefinition? Worth { get; set; }

    /// <summary>The rules for Debt, which need a Worth; null for a mode in which nobody can borrow.</summary>
    [Export] public DebtDefinition? Debt { get; set; }

    /// <summary>What buildings that touch do to each other; null for nothing.</summary>
    [Export] public NeighbourhoodDefinition? Neighbourhood { get; set; }

    /// <summary>What making a building Bigger takes; null when nobody can.</summary>
    [Export] public BiggerDefinition? Bigger { get; set; }

    /// <summary>The contract board; null for a mode without one.</summary>
    [Export] public ContractsDefinition? Contracts { get; set; }

    /// <summary>The Traders; null when none come.</summary>
    [Export] public TradersDefinition? Traders { get; set; }

    /// <summary>What a Broker's Office does; null for a mode without one.</summary>
    [Export] public BrokerageDefinition? Brokerage { get; set; }

    /// <summary>What Shares cost and pay, which need a Worth; null for a mode without them.</summary>
    [Export] public ShareDefinition? Shares { get; set; }

    /// <summary>How a Side is bought out and when the match closes, for a mode won that way; null for any other.</summary>
    [Export] public BuyoutDefinition? Buyouts { get; set; }

    /// <summary>What Heroes cost and count for; null for a mode in which they are what they are elsewhere.</summary>
    [Export] public HeroRulesDefinition? Heroes { get; set; }

    /// <summary>The Back Market and its Schemes; null for a mode without one.</summary>
    [Export] public SchemesDefinition? Schemes { get; set; }

    /// <summary>The Auction House and its Patents; null for a mode without one.</summary>
    [Export] public PatentsDefinition? Patents { get; set; }

    /// <summary>The rules for the shocks of the world; null for a mode in which none come.</summary>
    [Export] public ShocksDefinition? Shocks { get; set; }

    /// <summary>What partners can do for each other; null for a mode in which they share nothing.</summary>
    [Export] public PartnersDefinition? Partners { get; set; }

    /// <summary>How many times a second a Side's automatic lines may trade.</summary>
    [Export(PropertyHint.Range, "1,30,1")] public int LineTradesPerSecond { get; set; }

    /// <summary>The most pieces one line trades each time.</summary>
    [Export] public int LineTradeAmount { get; set; }

    /// <summary>How long from one remembered price of a Good to the next, in seconds.</summary>
    [Export] public int PriceSampleSeconds { get; set; }

    /// <summary>How many past prices of each Good are remembered.</summary>
    [Export] public int PriceSamples { get; set; }

    /// <summary>The least pieces traded at once that the ticker reports.</summary>
    [Export] public int LargeTrade { get; set; }

    /// <summary>How many entries the ticker holds.</summary>
    [Export] public int TickerLength { get; set; }

    public EconomyRecord ToRecord() => new()
    {
        OpeningCredits = OpeningCredits,
        StockpileRoom = StockpileRoom,
        SettlementSeconds = SettlementSeconds,
        SaleFeePerMille = SaleFeePerMille,
        ShelfDriftPerMille = ShelfDriftPerMille,
        ExchangeCells = ExchangeCells,
        ExchangeClearCells = ExchangeClearCells,
        Land = Land?.ToRecord(),
        Freight = Freight?.ToRecord(),
        Worth = Worth?.ToRecord(),
        Debt = Debt?.ToRecord(),
        Neighbourhood = Neighbourhood?.ToRecord(),
        Bigger = Bigger?.ToRecord(),
        Contracts = Contracts?.ToRecord(),
        Traders = Traders?.ToRecord(),
        Brokerage = Brokerage?.ToRecord(),
        Shares = Shares?.ToRecord(),
        Buyouts = Buyouts?.ToRecord(),
        Heroes = Heroes?.ToRecord(),
        Schemes = Schemes?.ToRecord(),
        Patents = Patents?.ToRecord(),
        Shocks = Shocks?.ToRecord(),
        Partners = Partners?.ToRecord(),
        LineTradesPerSecond = LineTradesPerSecond,
        LineTradeAmount = LineTradeAmount,
        PriceSampleSeconds = PriceSampleSeconds,
        PriceSamples = PriceSamples,
        LargeTrade = LargeTrade,
        TickerLength = TickerLength,
    };
}
