using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Glades;
using NexusClash.MapEvents;
using NexusClash.Research;
using NexusClash.Systems.Goods;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Victory;

namespace NexusClash.Match;

/// <summary>Editor-authored Match mode: how Match setup shows it, and the rules a match in it is played by.</summary>
[GlobalClass]
public sealed partial class MatchModeDefinition : Resource
{
    /// <summary>The stable id Match settings, presets and Replays name it by.</summary>
    [Export] public string Id { get; set; } = string.Empty;

    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What a match in it is like, in one sentence.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>True once it can really be played: Match setup lists it. The debug menu starts the others.</summary>
    [Export] public bool Offered { get; set; }

    /// <summary>The width and depth of the Standard Map preset in it, in metres; 0 for as large as the preset says.</summary>
    [Export] public int StandardMapSide { get; set; }

    /// <summary>The rule that decides Defeat and the match's end.</summary>
    [Export] public VictoryRuleKind Victory { get; set; }

    /// <summary>Where the Goods of a Side are held and how they get to where they are used.</summary>
    [Export] public LogisticsKind Logistics { get; set; }

    /// <summary>How big trays and Depots are; null for a mode where each Side has a Stockpile.</summary>
    [Export] public LocalStoresDefinition? Stores { get; set; }

    /// <summary>The roads one can build in it; null for a mode without any.</summary>
    [Export] public RoadsDefinition? Roads { get; set; }

    /// <summary>The Carts that drive on them; null for a mode without any.</summary>
    [Export] public CartsDefinition? Carts { get; set; }

    /// <summary>Who uses power and how it is spread; null for a mode without any.</summary>
    [Export] public PowerDefinition? Power { get; set; }

    /// <summary>The Tiers its HQs grow through; null for a mode without any.</summary>
    [Export] public TiersDefinition? Tiers { get; set; }

    /// <summary>What Sides can learn in it; null for a mode without research.</summary>
    [Export] public ResearchDefinition? Research { get; set; }

    /// <summary>Its Weather cycle; null for a mode without one.</summary>
    [Export] public WeatherDefinition? Weather { get; set; }

    /// <summary>Offers between Sides; null for a mode without any.</summary>
    [Export] public OffersDefinition? Offers { get; set; }

    /// <summary>How many Workers each Side starts with; 0 to leave that to its Faction.</summary>
    [Export] public int OpeningWorkers { get; set; }

    /// <summary>How long the Goods of a cleared tree or rock lie on the ground that nobody had a hand free for; 0 when they are lost.</summary>
    [Export] public float ClearedGoodsSeconds { get; set; }

    /// <summary>Whether Workers that clear bring each load home before they go on.</summary>
    [Export] public bool CarriesClearedGoods { get; set; }

    /// <summary>Long shifts, Tools, upgrades and what waste does; null for a mode without those.</summary>
    [Export] public WorkshopsDefinition? Workshops { get; set; }

    /// <summary>Meals, hunger and what homes can become; null for a mode where nobody wants anything.</summary>
    [Export] public PeopleDefinition? People { get; set; }

    /// <summary>How batteries work; null in a mode where no Unit has any.</summary>
    [Export] public BatteriesDefinition? Batteries { get; set; }

    /// <summary>How Units get hurt and well again; null for a mode where they only lose HP.</summary>
    [Export] public HurtDefinition? Hurt { get; set; }

    /// <summary>The Packs of fighters, what buildings mend with and how a Depot at the front is filled; null for a mode without those.</summary>
    [Export] public SupplyDefinition? Supply { get; set; }

    /// <summary>How much slower its fights are; null for as fast as the definitions say.</summary>
    [Export] public PaceDefinition? Pace { get; set; }

    /// <summary>What each Side starts with besides its Faction's own opening Goods, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> OpeningGoods { get; set; } = new();

    /// <summary>How long a factory stands still after an order to switch to another of its recipes.</summary>
    [Export] public float RecipeSwitchSeconds { get; set; }

    /// <summary>On when nobody can fight: no weapons, no Combat units, no stealing and no buildings only for fighting.</summary>
    [Export] public bool CombatOff { get; set; }

    /// <summary>The Market and the Credits of each Side; null for a mode without them.</summary>
    [Export] public EconomyDefinition? Economy { get; set; }

    /// <summary>Its Map events; null for a mode without any.</summary>
    [Export] public MapEventsDefinition? Events { get; set; }

    /// <summary>Its Glades; null for a mode without any.</summary>
    [Export] public GladesDefinition? Glades { get; set; }

    /// <summary>How much of a Map's ground for two Sides each further Side adds, in percent. With 50 every Side has as much as with two; with 0 a Map is as big for four.</summary>
    [Export] public int GroundPerMoreSidePercent { get; set; }

    /// <summary>The ids of the buildings every Faction can place in this mode besides its own, in the order the build bar shows them. A Resource Station is only offered where the Map has its Raw resource.</summary>
    [Export] public string[] Buildings { get; set; } = [];

    /// <summary>The pages of the build bar, in the order of their keys, for a mode with more buildings than keys. A building goes on the first one that holds it, or on the first of all.</summary>
    [Export] public BuildPageDefinition[] BuildPages { get; set; } = [];

    /// <summary>How living Deposits grow back and steady ones give; null when every Deposit runs out.</summary>
    [Export] public DepositGrowthDefinition? DepositGrowth { get; set; }

    /// <summary>How Bots play it when it is won on the Market; null when they fight.</summary>
    [Export] public BusinessBotDefinition? BusinessBot { get; set; }

    /// <summary>How Bots go about Glades, Map events and peoples in a mode without a Market, and their levels; null when they leave them alone.</summary>
    [Export] public FieldBotDefinition? FieldBot { get; set; }

    /// <summary>The Match settings only this mode has; null for none.</summary>
    [Export] public ModeSettingsDefinition? OwnSettings { get; set; }

    /// <summary>On when Match setup doesn't show the Starting resources, because the mode's own settings take their place. They are Standard then.</summary>
    [Export] public bool HidesStartingResources { get; set; }

    public MatchModeRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Victory = Victory,
        Logistics = Logistics,
        Stores = Stores?.ToRecord(),
        Roads = Roads?.ToRecord(),
        Carts = Carts?.ToRecord(),
        Power = Power?.ToRecord(),
        Tiers = Tiers?.ToRecord(),
        Research = Research?.ToRecord(),
        Weather = Weather?.ToRecord(),
        Offers = Offers?.ToRecord(),
        OpeningWorkers = OpeningWorkers,
        ClearedGoodsSeconds = ClearedGoodsSeconds,
        CarriesClearedGoods = CarriesClearedGoods,
        Workshops = Workshops?.ToRecord(),
        People = People?.ToRecord(),
        Batteries = Batteries?.ToRecord(),
        Hurt = Hurt?.ToRecord(),
        Supply = Supply?.ToRecord(),
        Pace = Pace?.ToRecord(),
        OpeningGoods = AuthoredGoods.ToAmounts(OpeningGoods),
        RecipeSwitchSeconds = RecipeSwitchSeconds,
        IsCombatOff = CombatOff,
        Economy = Economy?.ToRecord(),
        Events = Events?.ToRecord(),
        Glades = Glades?.ToRecord(),
        GroundPerMoreSidePercent = GroundPerMoreSidePercent,
        Buildings = AuthoredIds.ToIds(Buildings),
        DepositGrowth = DepositGrowth?.ToRecord(),
        BusinessBot = BusinessBot?.ToRecord(),
        FieldBot = FieldBot?.ToRecord(),
    };
}
