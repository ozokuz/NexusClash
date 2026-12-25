using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// How a Bot plays one Faction: what names that Faction's own buildings and Goods, apart from the
/// <see cref="BotTuningRecord"/> all Factions share. The Bot skips a building the Faction may not place.
/// </summary>
public sealed record BotPlanRecord
{
    /// <summary>
    /// The buildings of the opening build order, first to last. The Bot keeps one of each standing, and
    /// a Resource Station of the Raw resource while the Map has Deposits of it in reach, before it moves on.
    /// </summary>
    public ValueList<DefinitionId> Opening { get; init; } = [];

    /// <summary>The further buildings the Bot adds once the opening is done, the first due one first.</summary>
    public ValueList<BotExpansionRecord> Expansions { get; init; } = [];

    /// <summary>
    /// How many times a fighting Unit's build cost the Stockpile should hold: with less of a Good the
    /// Bot adds a factory that makes it, with all of it another Production building.
    /// </summary>
    public int StockedFighterCosts { get; init; }

    /// <summary>The Bot adds a building with Housing once its Side has no more free places than this; unused without Housing.</summary>
    public int SpareHousing { get; init; }

    /// <summary>
    /// The Bot stops paying for arrivals while the Stockpile holds less than this of the Good they take, and starts
    /// again at twice as much; 0 always pays. Unused without paid arrivals.
    /// </summary>
    public int ArrivalPriceReserve { get; init; }

    /// <summary>
    /// The Bot lets a factory's crew go once the Stockpile holds this many times what its fighters need
    /// of the Good; 0 keeps them inside. Unused without buildings that need a crew.
    /// </summary>
    public int CrewReleaseStock { get; init; }

    /// <summary>How many Units that steal the Bot keeps, whatever else it can Retrain; unused without a Unit that steals.</summary>
    public int Thieves { get; init; }

    /// <summary>How many fighters that are stronger on their home ground the Bot trains; they stay at home. Unused without such a Unit.</summary>
    public int HomeGuards { get; init; }

    /// <summary>How many fighters the Bot gathers for an attack; 0 for as many as is usual.</summary>
    public int WaveSize { get; init; }

    /// <summary>
    /// True when Workers beyond the first of each Station go where the Stockpile holds least, rather than evenly to all: for a
    /// Faction whose fighters cost mostly one gathered Good.
    /// </summary>
    public bool StaffsByNeed { get; init; }

    /// <summary>
    /// How long into a match the Bot goes all in: it keeps no Reserve, sends waves twice as strong, no longer calls its attacks
    /// back to its HQ, and its Hero no longer goes home to heal, so that a match nobody is winning ends. Null for never.
    /// </summary>
    public float? AllInAfterSeconds { get; init; }

    /// <summary>
    /// The Raw resources whose Stations get their first Worker before the others', in this order. The
    /// rest follow in the order of the Faction's Stations.
    /// </summary>
    public ValueList<DefinitionId> StaffFirst { get; init; } = [];

    /// <summary>When taking a Worker off gathering a Raw resource, to build, costs the Side more than the walk.</summary>
    public ValueList<BotScarceGoodRecord> ScarceGoods { get; init; } = [];

    /// <summary>The metres of walking it is worth to take a builder from another Station instead of one that would be left short of Workers.</summary>
    public float UnderstaffedDonorPenalty { get; init; }

    /// <summary>The metres of walking it is worth to take another Worker to build instead of one carrying cargo.</summary>
    public float CargoDonorPenalty { get; init; }
}

/// <summary>
/// A building the Bot adds more of after its opening: a factory while what it makes is short, a Production
/// building while its Units' costs are plentiful, and one that brings Units while the Side has room for them.
/// </summary>
public sealed record BotExpansionRecord
{
    public required DefinitionId Building { get; init; }

    /// <summary>The most of it the Bot has, Construction sites included.</summary>
    public int MaxCount { get; init; }

    /// <summary>What the Stockpile must hold before the Bot adds one, besides its cost.</summary>
    public GoodAmounts MinStockpile { get; init; } = [];

    /// <summary>
    /// True when the Bot adds it even while it saves for its Hero building or a second HQ: for a factory of a Good those
    /// take and its fighters keep using up, or the saving might never end.
    /// </summary>
    public bool WhileSaving { get; init; }
}

/// <summary>A Raw resource that is scarce while the Stockpile holds less of it than <see cref="Below"/>.</summary>
public sealed record BotScarceGoodRecord
{
    public required DefinitionId Good { get; init; }
    public int Below { get; init; }

    /// <summary>A Good whose amount in the Stockpile is added to <see cref="Below"/>; null for none.</summary>
    public DefinitionId? ComparedTo { get; init; }

    /// <summary>The metres of walking it is worth to take another Worker instead of one gathering it while it is scarce.</summary>
    public float DonorPenalty { get; init; }
}
