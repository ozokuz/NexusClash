using System.Linq;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Definitions;

/// <summary>What an <see cref="EnvironmentRecord"/> is like in one Match mode, whose longer chains need other Raw resources.</summary>
public sealed record EnvironmentModeRecord
{
    /// <summary>The Match mode it is for.</summary>
    public required DefinitionId Mode { get; init; }

    /// <summary>Every Raw resource its Maps have in that mode, in place of <see cref="EnvironmentRecord.RawResources"/>, in the order the generator draws them.</summary>
    public required ValueList<RawResourceRules> RawResources { get; init; }

    /// <summary>What covers its Maps in that mode, in place of <see cref="EnvironmentRecord.Fills"/>.</summary>
    public ValueList<FillRecord> Fills { get; init; } = [];

    /// <summary>How far apart the centres of two Clusters stay in that mode, in metres; 0 for the Map generator's own distance.</summary>
    public float ClusterSpacing { get; init; }

    /// <summary>What its air is like in that mode; null where everybody breathes everywhere.</summary>
    public AirRecord? Air { get; init; }

    /// <summary>What its cold is like in that mode; null where nothing freezes.</summary>
    public WarmthRecord? Warmth { get; init; }

    /// <summary>The clock by which ground on its Maps opens and closes in that mode; null where all of it stays as it is.</summary>
    public TimedGroundRecord? TimedGround { get; init; }

    /// <summary>Which buildings stand only on ground with a kind of cover there.</summary>
    public ValueList<BuildingGroundRecord> Grounds { get; init; } = [];

    /// <summary>The kinds of cover that count in that mode, besides <see cref="EnvironmentRecord.Covers"/>.</summary>
    public ValueList<CoverKindRecord> Covers { get; init; } = [];

    /// <summary>The animals that live there in that mode, in place of <see cref="EnvironmentRecord.Wildlife"/>.</summary>
    public ValueList<WildlifeRecord> Wildlife { get; init; } = [];

    /// <summary>The places worth moving for on its Maps in that mode, in place of the Environment's own; empty for none.</summary>
    public ValueList<SpecialPlaceRecord> Places { get; init; } = [];

    /// <summary>The Weather cycle there in a Match mode that has none elsewhere, in place of <see cref="MatchModeRecord.Weather"/>; null for the mode's own.</summary>
    public WeatherRecord? Weather { get; init; }

    /// <summary>The Deposits that come while a match of that mode runs; null where none do.</summary>
    public ComingDepositsRecord? ComingDeposits { get; init; }

    /// <summary>The pieces of a fill that every Storm moves in that mode; null where all of them stay.</summary>
    public MovingFillRecord? MovingFill { get; init; }

    /// <summary>The patience all Sides share there in that mode; null where nobody minds them.</summary>
    public PatienceRecord? Patience { get; init; }

    /// <summary>What Goods cost on the Market there that have no price elsewhere.</summary>
    public Goods.GoodAmounts Prices { get; init; } = [];

    /// <summary>Which Goods buildings and Units cost there in place of what they cost elsewhere, as nobody finds that.</summary>
    public ValueList<CostSwap> CostSwaps { get; init; } = [];

    /// <summary>Recipes as they are there in that mode, each in place of the one of the same id.</summary>
    public ValueList<FactoryRecipeRecord> Recipes { get; init; } = [];

    /// <summary>How full the Shelves of the Exchange are there when a match begins; those of the other Goods are as full as always.</summary>
    public ValueList<OpeningShelf> OpeningShelves { get; init; } = [];
}

/// <summary>The Exchange begins with <paramref name="Percent"/> of the usual Shelf of <paramref name="Good"/>, in a world that has plenty of it or hardly any. So its price begins lower or higher, and drifts back with the Shelf.</summary>
public readonly record struct OpeningShelf(DefinitionId Good, int Percent);

/// <summary>In a cost, <paramref name="By"/> takes the place of as much <paramref name="Good"/>.</summary>
public readonly record struct CostSwap(DefinitionId Good, DefinitionId By)
{
    /// <summary><paramref name="cost"/> with every one of <paramref name="swaps"/> made.</summary>
    public static GoodAmounts In(GoodAmounts cost, ValueList<CostSwap> swaps) => [.. cost.Select(amount => In(amount, swaps))];

    /// <summary>The same for <paramref name="choices"/> of which one is paid; of two that are the same Good then, the first stays.</summary>
    public static ValueList<GoodAmount> InChoices(ValueList<GoodAmount> choices, ValueList<CostSwap> swaps) =>
        [.. choices.Select(choice => In(choice, swaps)).DistinctBy(choice => choice.Good)];

    private static GoodAmount In(GoodAmount amount, ValueList<CostSwap> swaps) =>
        swaps.Where(swap => swap.Good == amount.Good).Select(swap => amount with { Good = swap.By }).FirstOrDefault(amount);
}

/// <summary>Where <paramref name="Building"/> may stand in a world: only on ground with cover of kind <paramref name="Kind"/>, such as a farm on the soft ground round a hot spring.</summary>
/// <param name="Building">What needs it.</param>
/// <param name="Kind">The kind of cover. A Deposit gives it, or a finished building, whether that works just then or not.</param>
/// <param name="ToWork">True when it also needs that cover at every moment to work, such as a field under a lamp, which grows nothing while the lamp is dark.</param>
public sealed record BuildingGroundRecord(DefinitionId Building, DefinitionId Kind, bool ToWork = false);
