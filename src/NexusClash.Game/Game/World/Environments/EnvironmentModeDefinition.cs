using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.World.MapGeneration;
using NexusClash.World.Places;
using NexusClash.World.Wildlife;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: what an <see cref="EnvironmentDefinition"/> is like in one Match mode.</summary>
[GlobalClass]
public sealed partial class EnvironmentModeDefinition : Resource
{
    /// <summary>The id of the Match mode it is for.</summary>
    [Export] public string Mode { get; set; } = string.Empty;

    /// <summary>What playing there is like in that mode, in one sentence; empty for the Environment's own.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>What is different there in this mode, and who or what it is good and hard for; empty for what the Environment says.</summary>
    [Export(PropertyHint.MultilineText)] public string Rule { get; set; } = string.Empty;
    [Export(PropertyHint.MultilineText)] public string GoodFor { get; set; } = string.Empty;
    [Export(PropertyHint.MultilineText)] public string HardFor { get; set; } = string.Empty;

    /// <summary>Every Raw resource its Maps have in that mode, in the order Match setup lists them. Reordering them changes the Map a Map seed generates.</summary>
    [Export] public RawResourceDefinition[] RawResources { get; set; } = [];

    /// <summary>What covers its Maps in that mode, in place of the Environment's own <see cref="EnvironmentDefinition.Fills"/>; empty for open country.</summary>
    [Export] public FillDefinition[] Fills { get; set; } = [];

    /// <summary>How much of its Maps <see cref="Fills"/> cover in that mode; null for as much as they say themselves.</summary>
    [Export] public FillSharesDefinition? FillShares { get; set; }

    /// <summary>How far apart the centres of two Clusters stay in that mode, in metres; 0 for the Map generator's own distance. Closer Clusters leave room for more of them.</summary>
    [Export] public float ClusterSpacing { get; set; }

    /// <summary>What its air is like in that mode; null where everybody breathes everywhere.</summary>
    [Export] public AirDefinition? Air { get; set; }

    /// <summary>What its cold is like in that mode; null where nothing freezes.</summary>
    [Export] public WarmthDefinition? Warmth { get; set; }

    /// <summary>The clock by which ground opens and closes in that mode, and the Maps for it; null where all ground stays as it is.</summary>
    [Export] public TimedGroundDefinition? TimedGround { get; set; }

    /// <summary>By the id of a building, the id of the kind of cover the ground must have for it to stand there.</summary>
    [Export] public Godot.Collections.Dictionary<string, string> Grounds { get; set; } = [];

    /// <summary>The ids of those among them that also work only while their ground has that cover, such as a field under a lamp.</summary>
    [Export] public string[] WorkOnlyOnGround { get; set; } = [];

    /// <summary>The kinds of cover that count in that mode besides those of the Environment.</summary>
    [Export] public CoverKindDefinition[] Covers { get; set; } = [];

    /// <summary>By the id of a Good that buildings and Units cost elsewhere, the id of the one they cost here in its place.</summary>
    [Export] public Godot.Collections.Dictionary<string, string> CostSwaps { get; set; } = [];

    /// <summary>Recipes as they are here in that mode, each in place of the one of the same id, or besides all others when no other has it.</summary>
    [Export] public Match.FactoryRecipeDefinition[] Recipes { get; set; } = [];

    /// <summary>The animals of its Maps in that mode, in place of the Environment's own <see cref="EnvironmentDefinition.Wildlife"/>; empty for none.</summary>
    [Export] public WildlifeDefinition[] Wildlife { get; set; } = [];

    /// <summary>The places worth moving for on its Maps in that mode, in place of the Environment's own; empty for none.</summary>
    [Export] public SpecialPlaceDefinition[] Places { get; set; } = [];

    /// <summary>The Weather cycle there in a mode that has none of its own; null for the mode's.</summary>
    [Export] public Match.WeatherDefinition? Weather { get; set; }

    /// <summary>The Deposits that come while a match of that mode runs; null where none do.</summary>
    [Export] public ComingDepositsDefinition? ComingDeposits { get; set; }

    /// <summary>The pieces of one of the <see cref="Fills"/> that every Storm moves; null where all stay.</summary>
    [Export] public MovingFillDefinition? MovingFill { get; set; }

    /// <summary>The patience all Sides share in that mode; null where nobody minds them.</summary>
    [Export] public PatienceDefinition? Patience { get; set; }

    /// <summary>By the id of a Good nobody trades elsewhere, its usual price on the Market here.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Prices { get; set; } = [];

    /// <summary>By the id of a Good, how full its Shelf is when a match begins, in percent of the usual. The price follows: with a quarter of the Shelf a Good begins at twice its price.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> OpeningShelves { get; set; } = [];

    public EnvironmentModeRecord ToRecord() => new()
    {
        Mode = new DefinitionId(Mode),
        RawResources = [.. RawResources.Select(raw => raw.ToRecord())],
        Fills = FillShares is { } shares ? [.. FillDefinition.ToRecords(Fills).Select(shares.ApplyTo)] : FillDefinition.ToRecords(Fills),
        ClusterSpacing = ClusterSpacing,
        Air = Air?.ToRecord(),
        Warmth = Warmth?.ToRecord(),
        TimedGround = TimedGround?.ToRecord(),
        Grounds = [.. Grounds.Select(ground => new BuildingGroundRecord(new DefinitionId(ground.Key), new DefinitionId(ground.Value), WorkOnlyOnGround.Contains(ground.Key)))],
        Covers = [.. Covers.Select(kind => kind.ToRecord())],
        Wildlife = [.. Wildlife.Select(animal => animal.ToRecord())],
        Places = [.. Places.Select(place => place.ToRecord())],
        Weather = Weather?.ToRecord(),
        ComingDeposits = ComingDeposits?.ToRecord(),
        MovingFill = MovingFill?.ToRecord(),
        Patience = Patience?.ToRecord(),
        Prices = Systems.Goods.AuthoredGoods.ToAmounts(Prices),
        Recipes = [.. Recipes.Select(recipe => recipe.ToRecord())],
        OpeningShelves = [.. OpeningShelves.Select(shelf => new OpeningShelf(new DefinitionId(shelf.Key), shelf.Value))],
        CostSwaps = [.. CostSwaps.Select(swap => new CostSwap(new DefinitionId(swap.Key), new DefinitionId(swap.Value)))],
    };
}
