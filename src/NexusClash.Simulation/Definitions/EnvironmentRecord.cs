using System;
using System.Linq;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// An Environment: the world a match is played in, as data. The Map generator reads what lies on its
/// ground. A system that works differently between worlds reads a value of this record; nothing compares
/// its <see cref="Id"/>.
/// </summary>
public sealed record EnvironmentRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>
    /// The Raw resources its Maps have Clusters of, and which of them form Starter Clusters. The generator
    /// draws them in this order, so reordering them changes every Map. A Match mode among the <see cref="Modes"/> has its own instead.
    /// </summary>
    public required ValueList<RawResourceRules> RawResources { get; init; }

    /// <summary>What covers its Maps between the Clusters; empty for open country. The Map generator lays the first, and the others are for what is put there later. A Match mode among the <see cref="Modes"/> has its own instead.</summary>
    public ValueList<FillRecord> Fills { get; init; } = [];

    /// <summary>How far apart the centres of two Clusters stay on its Maps, in metres; 0 for the Map generator's own distance.</summary>
    public float ClusterSpacing { get; init; }

    /// <summary>What buildings and Units cost in place of other Goods, in the Match mode it is played in (<see cref="EnvironmentModeRecord.CostSwaps"/>).</summary>
    public ValueList<CostSwap> CostSwaps { get; init; } = [];

    /// <summary>Recipes that are different there, in the Match mode it is played in (<see cref="EnvironmentModeRecord.Recipes"/>).</summary>
    public ValueList<FactoryRecipeRecord> Recipes { get; init; } = [];

    /// <summary>How full some Shelves of the Exchange are when a match begins, in the Match mode it is played in (<see cref="EnvironmentModeRecord.OpeningShelves"/>).</summary>
    public ValueList<OpeningShelf> OpeningShelves { get; init; } = [];

    /// <summary>What is different in some Match modes; the others are played as this record says.</summary>
    public ValueList<EnvironmentModeRecord> Modes { get; init; } = [];

    /// <summary>What its Storms do in a Match mode with a Weather cycle (<see cref="WeatherRecord"/>); null when it has none.</summary>
    public StormRecord? Storm { get; init; }

    /// <summary>What its air is like in the Match mode it is played in (<see cref="EnvironmentModeRecord.Air"/>); null where everybody breathes everywhere.</summary>
    public AirRecord? Air { get; init; }

    /// <summary>What its cold is like; null where nothing freezes.</summary>
    public WarmthRecord? Warmth { get; init; }

    /// <summary>The clock by which ground on its Maps opens and closes, in the Match mode it is played in (<see cref="EnvironmentModeRecord.TimedGround"/>); null where all of it stays as it is.</summary>
    public TimedGroundRecord? TimedGround { get; init; }

    /// <summary>The layout of its Maps where a clock closes low ground, with every state its Storms add; null on others.</summary>
    private TimedLandRules? TimedLand => TimedGround is not { Land: TimedLandRecord land } timed ? null
        : new TimedLandRules(
            land,
            [.. timed.Turns.Select(turn => turn.Closed).Concat(land.Channels == null ? [] : [TimedLandRecord.EveryMark]).Concat((land.Islands != null ? [] : Storm?.Hazards ?? []).Select(hazard => hazard.Flood).OfType<FloodRecord>().SelectMany(flood => new[] { flood.OmenClosed, flood.Closed })).Distinct()],
            land.Channels != null ? TimedLandRecord.EveryMark : timed.EverClosed | (land.LevelMarks.Count > 0 ? 1 << (land.LevelMarks[0] - 1) : 0));

    /// <summary>Which buildings stand only on ground with a kind of cover.</summary>
    public ValueList<BuildingGroundRecord> Grounds { get; init; } = [];

    /// <summary>Where a Field Laboratory finds samples here, in a Match mode with research (<see cref="ResearchRecord.Samples"/>); empty when nothing is strange.</summary>
    public ValueList<StrangePlaceRecord> StrangePlaces { get; init; } = [];

    /// <summary>The animals that live in it, in the Match mode it is played in (<see cref="EnvironmentModeRecord.Wildlife"/>); empty where there are none.</summary>
    public ValueList<WildlifeRecord> Wildlife { get; init; } = [];

    /// <summary>The places worth moving for on its Maps, in the Match mode it is played in (<see cref="EnvironmentModeRecord.Places"/>); empty where there are none.</summary>
    public ValueList<SpecialPlaceRecord> Places { get; init; } = [];

    /// <summary>Its own Weather cycle in the Match mode it is played in (<see cref="EnvironmentModeRecord.Weather"/>); null for the mode's.</summary>
    public WeatherRecord? Weather { get; init; }

    /// <summary>The Deposits that come while a match runs, in the Match mode it is played in (<see cref="EnvironmentModeRecord.ComingDeposits"/>); null where none do.</summary>
    public ComingDepositsRecord? ComingDeposits { get; init; }

    /// <summary>The pieces of a fill that every Storm moves, in the Match mode it is played in (<see cref="EnvironmentModeRecord.MovingFill"/>); null where all of them stay.</summary>
    public MovingFillRecord? MovingFill { get; init; }

    /// <summary>The patience all Sides share, in the Match mode it is played in (<see cref="EnvironmentModeRecord.Patience"/>); null where nobody minds them.</summary>
    public PatienceRecord? Patience { get; init; }

    /// <summary>What Goods cost on its Market that have no price elsewhere, in the Match mode it is played in (<see cref="EnvironmentModeRecord.Prices"/>).</summary>
    public Goods.GoodAmounts Prices { get; init; } = [];

    /// <summary>The kinds of cover that count in it; empty in a world where nothing does.</summary>
    public ValueList<CoverKindRecord> Covers { get; init; } = [];

    /// <summary>The most Elevation levels its Maps may have above the base; 0 allows only Flat ones.</summary>
    public int MaxElevationLevels { get; init; }

    /// <summary>The shocks that can hit its Market, in a Match mode that has rules for them (<see cref="ShocksRecord"/>).</summary>
    public ValueList<ShockRecord> Shocks { get; init; } = [];

    /// <summary>
    /// This Environment as a match in <paramref name="mode"/> is played in it, with that mode's Raw resources and fills. Everything
    /// that asks an Environment what its Maps hold asks this one.
    /// </summary>
    public EnvironmentRecord PlayedIn(DefinitionId mode) => Modes.FirstOrDefault(own => own.Mode == mode) is EnvironmentModeRecord played
        ? this with { RawResources = played.RawResources, Fills = played.Fills, ClusterSpacing = played.ClusterSpacing, CostSwaps = played.CostSwaps, Recipes = played.Recipes, OpeningShelves = played.OpeningShelves, Air = played.Air, Warmth = played.Warmth, TimedGround = played.TimedGround, Grounds = played.Grounds, Covers = [.. Covers, .. played.Covers], Wildlife = played.Wildlife, Places = played.Places, ComingDeposits = played.ComingDeposits, MovingFill = played.MovingFill, Patience = played.Patience, Prices = played.Prices, Weather = played.Weather, Modes = [] }
        : this;

    /// <summary>What kind of animal <paramref name="unit"/> is here; null when it is none.</summary>
    public WildlifeRecord? FindAnimal(DefinitionId unit)
    {
        foreach (WildlifeRecord animal in Wildlife)
        {
            if (animal.Unit == unit)
            {
                return animal;
            }
        }

        return null;
    }

    /// <summary>How fast Workers gather <paramref name="good"/> from its Deposits here, as a share of their usual speed; 0 when they can't.</summary>
    public float GatherSpeedOf(DefinitionId good)
    {
        foreach (RawResourceRules raw in RawResources)
        {
            if (raw.Good == good)
            {
                return raw.GatherSpeed;
            }
        }

        return 1f;
    }

    /// <summary>True when its Maps have Deposits of <paramref name="good"/> that Workers gather at their full speed, or a fill that Stations gather it from.</summary>
    public bool GathersAtFullSpeed(DefinitionId good) => RawResources.Any(raw => raw.Good == good && raw.GatherSpeed >= 1f) || Fills.Any(fill => fill.Good == good && fill.IsGathered);

    /// <summary>The Yield of a new Deposit of <paramref name="good"/> here, before the Deposit yield Match setting, when it isn't the Good's own; else 0.</summary>
    public int OwnYieldOf(DefinitionId good) => RawResources.FirstOrDefault(raw => raw.Good == good)?.Yield ?? 0;

    /// <summary>The frozen water on its Maps; null for none.</summary>
    public FrozenWaterRecord? Water { get; init; }

    /// <summary>The fill <paramref name="id"/>; null for none, or when it has no such fill.</summary>
    public FillRecord? FindFill(DefinitionId? id) => id is DefinitionId named ? Fills.FirstOrDefault(fill => fill.Id == named) : null;

    /// <summary>True when the Deposits of <paramref name="good"/> are dead matter here and never grow back.</summary>
    public bool IsLifeless(DefinitionId good) => RawResources.Any(raw => raw.Good == good && raw.IsLifeless);

    /// <summary>True when what covers its Maps takes the place of Clusters of <paramref name="good"/> (<see cref="FillRecord.ReplacesClusters"/>).</summary>
    public bool IsReplaced(DefinitionId good) => Fills.FirstOrDefault() is { ReplacesClusters: true } fill && fill.Good == good;

    /// <summary>The Goods that lie on its Maps with these <paramref name="settings"/>: those of its Clusters, and of what covers them.</summary>
    public DefinitionId[] GoodsOn(MapSettings settings) =>
        [.. RawResources.Select(raw => raw.Good).Where(good => settings.ClustersOf(good) > 0 && !IsReplaced(good)).Concat(Fills.Select(fill => fill.Good)).Distinct()];

    /// <summary><paramref name="rules"/> for a Map of this Environment.</summary>
    public MapGenerationRules ApplyTo(MapGenerationRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules with
        {
            RawResources = [.. RawResources.Where(raw => !IsReplaced(raw.Good))],
            Fill = Fills.FirstOrDefault(),
            FillGroups = [.. Fills.Where(fill => fill.Among != null)],
            Water = Water,
            FillLayout = Fills.FirstOrDefault()?.Layout ?? rules.FillLayout,
            MaxElevationLevels = MaxElevationLevels,
            TimedLand = TimedLand,
            ClusterSpacing = ClusterSpacing > 0f ? ClusterSpacing : rules.ClusterSpacing,
        };
    }

    /// <summary>
    /// <paramref name="map"/> for this Environment, for Map settings and Map presets, which don't name one:
    /// Clusters of its own Raw resources, in its order, as many as <paramref name="map"/> has or else its
    /// default, and no more Elevation levels than it allows. Settings that fit already stay equal.
    /// </summary>
    /// <param name="map">The settings to fit.</param>
    /// <param name="mode">
    /// The Match mode to fit them to. Where it has its own Raw resources here, counts that name only this Environment's usual ones,
    /// as those of the built-in Map presets do, were meant for fewer kinds of Cluster, so the mode's default stands in for each.
    /// </param>
    public MapSettings Fit(MapSettings map, DefinitionId mode)
    {
        ArgumentNullException.ThrowIfNull(map);
        bool isForUsual = Modes.Any(own => own.Mode == mode) && map.Clusters.All(clusters => RawResources.Any(raw => raw.Good == clusters.Good));
        return PlayedIn(mode).Fit(isForUsual ? map with { Clusters = [] } : map);
    }

    /// <summary><see cref="Fit(MapSettings, DefinitionId)"/> in a Match mode without Raw resources of its own.</summary>
    public MapSettings Fit(MapSettings map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return map with
        {
            Clusters =
            [
                .. RawResources.Select(raw => new ClusterCount(
                    raw.Good, map.Clusters.Any(clusters => clusters.Good == raw.Good) ? map.ClustersOf(raw.Good) : raw.DefaultClusters)),
            ],
            ElevationLevels = SimMath.Min(map.ElevationLevels, MaxElevationLevels),
            FillDensity = Fills.Count == 0 || map.FillDensity == Fills[0].UsualDensity ? null : map.FillDensity,
        };
    }
}
