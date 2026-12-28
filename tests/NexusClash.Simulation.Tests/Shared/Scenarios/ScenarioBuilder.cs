using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>
/// Declares a match staged at some point of play: a generated Map from a seed, the shipped
/// definitions, and per Side the Goods, buildings, Units and Bots it holds, laid out by the rules
/// a player builds by (every staged building passes <see cref="Match.CheckPlacement"/>). Nothing
/// happens until <see cref="Build"/>, which makes a fresh match from the declaration each call, so
/// a test, or a profiler, can run the same scenario as often as it likes. It uses only the Match
/// staging APIs and holds no xUnit code.
/// </summary>
internal sealed class ScenarioBuilder
{
    private readonly List<Action<Match>> _steps = new();
    private readonly List<SideId> _botSides = new();
    private readonly List<Func<IOrderSource>> _drivers = new();
    private MapSettings _mapSettings;
    private MatchDefinitions? _definitions;
    private Func<MatchDefinitions, MatchDefinitions>? _change;
    private DefinitionId? _mode;
    private DefinitionId? _world;
    private DefinitionId? _firstEvent;
    private int _eventSeed;
    private bool _fogOfWar = true;
    private bool _isOpenCountry;
    private (int Width, int Depth)? _flatGround;
    private DefinitionId[] _factions = [];

    private ScenarioBuilder(int seed, MatchFormat format)
    {
        Seed = seed;
        Format = format;
        _mapSettings = format == MatchFormat.OneVsOne ? TestMapSettings.Default : TestMapSettings.Standard(MapShape.Square, 128, 128);
    }

    public int Seed { get; }

    public MatchFormat Format { get; }

    /// <summary>The Sides of the scenario's Format, in Seat order.</summary>
    public IReadOnlyList<SideId> Sides => MatchFormats.Sides(Format);

    /// <summary>
    /// A match of <paramref name="format"/> on the Standard Map generated from <paramref name="seed"/>
    /// (128 m square past 1v1, as the Bot matches play), with the shipped definitions, Fog of war on,
    /// every Side knowing the enemy starting HQs and its opening Workers round its HQ.
    /// </summary>
    public static ScenarioBuilder OnGeneratedMap(int seed, MatchFormat format = MatchFormat.OneVsOne) => new(seed, format);

    /// <summary>Generates the Map from <paramref name="settings"/> instead of the Standard Map.</summary>
    public ScenarioBuilder WithMapSettings(MapSettings settings)
    {
        _mapSettings = settings;
        return this;
    }

    /// <summary>Plays on flat, open ground without Deposits or HQs instead of a generated Map: the steps put both there.</summary>
    public ScenarioBuilder OnFlatGround(int width, int depth)
    {
        _flatGround = (width, depth);
        return this;
    }

    /// <summary>Changes the definitions the match would otherwise be played by.</summary>
    public ScenarioBuilder WithChangedDefinitions(Func<MatchDefinitions, MatchDefinitions> change)
    {
        _change = change;
        return this;
    }

    /// <summary>Plays by <paramref name="definitions"/> instead of the shipped definitions.</summary>
    public ScenarioBuilder WithDefinitions(MatchDefinitions definitions)
    {
        _definitions = definitions;
        return this;
    }

    /// <summary>Plays the Match mode <paramref name="mode"/> of the definitions instead of their first.</summary>
    public ScenarioBuilder InMode(DefinitionId mode)
    {
        _mode = mode;
        return this;
    }

    /// <summary>
    /// Plays in the Environment <paramref name="world"/> as the Match mode has it: on a Map with its Raw resources and with the
    /// shipped definitions that can be used there, as the game narrows them.
    /// </summary>
    public ScenarioBuilder InWorld(DefinitionId world)
    {
        _world = world;
        return this;
    }

    /// <summary>Has <paramref name="mapEvent"/> on top of the deck of Map events, by an Event seed that shuffles it there. For a mode and a world that have it.</summary>
    public ScenarioBuilder WithFirstEvent(DefinitionId mapEvent)
    {
        _firstEvent = mapEvent;
        return this;
    }

    /// <summary>Draws what the match has by chance, such as its Map events and its neutral peoples, from <paramref name="seed"/> instead of 0.</summary>
    public ScenarioBuilder WithEventSeed(int seed)
    {
        _eventSeed = seed;
        return this;
    }

    /// <summary>Has the Sides play <paramref name="factions"/>, in Seat order.</summary>
    public ScenarioBuilder WithFactions(params DefinitionId[] factions)
    {
        _factions = factions;
        return this;
    }

    /// <summary>Has an order source of the scenario's own, made anew for each match, give Orders before the Bots.</summary>
    public ScenarioBuilder WithDriver(Func<IOrderSource> driver)
    {
        _drivers.Add(driver);
        return this;
    }

    /// <summary>Plays without Fog of war: every Side sees everything.</summary>
    public ScenarioBuilder WithoutFogOfWar()
    {
        _fogOfWar = false;
        return this;
    }

    /// <summary>Sets <paramref name="side"/>'s side-wide Goods to <paramref name="goods"/>.</summary>
    public ScenarioBuilder WithGoods(SideId side, GoodAmounts goods) => Stage(match => ScenarioStaging.SetGoods(match, side, goods));

    /// <summary>
    /// Has <paramref name="side"/> start at Tier number <paramref name="tier"/> of a Match mode with Tiers, 0 for the first (<see cref="Match.StageTier"/>).
    /// It counts from the start, so what is staged may be of that Tier wherever this is declared.
    /// </summary>
    public ScenarioBuilder AtTier(SideId side, int tier)
    {
        _steps.Insert(0, match => match.StageTier(side, tier));
        return this;
    }

    /// <summary>
    /// Stands a <paramref name="building"/> of <paramref name="side"/>'s beside its starting HQ, on its
    /// level; finished unless <paramref name="finished"/> is false, when it is a Construction site.
    /// </summary>
    public ScenarioBuilder WithBuilding(SideId side, DefinitionId building, bool finished = true) =>
        Stage(match => ScenarioStaging.AddNearHq(match, side, building, finished));

    /// <summary>
    /// Stands a finished Resource Station of <paramref name="side"/>'s for <paramref name="good"/> by
    /// the Deposit of it nearest its HQ on its level, and assigns <paramref name="workers"/> Workers to
    /// it: its idle Workers first, then new ones spawned beside the HQ.
    /// </summary>
    public ScenarioBuilder WithStation(SideId side, DefinitionId good, int workers = 0) =>
        Stage(match => ScenarioStaging.AddStation(match, side, good, workers));

    /// <summary>
    /// Spawns <paramref name="count"/> <paramref name="unit"/>s for <paramref name="side"/> in front of
    /// its HQ, or of <paramref name="besideHqOf"/>'s starting HQ, facing the map centre; Combat robots
    /// with a full Magazine unless <paramref name="loaded"/> is false.
    /// </summary>
    public ScenarioBuilder WithUnits(SideId side, DefinitionId unit, int count, bool loaded = true, SideId? besideHqOf = null) =>
        Stage(match => ScenarioStaging.SpawnNearHq(match, side, unit, count, loaded, besideHqOf ?? side));

    /// <summary>Runs <paramref name="step"/> on the match once everything declared before it is staged.</summary>
    public ScenarioBuilder WithStep(Action<Match> step) => Stage(step);

    private ScenarioBuilder Stage(Action<Match> step)
    {
        _steps.Add(step);
        return this;
    }

    /// <summary>Declares <paramref name="declare"/> for each of the scenario's Sides, in Seat order.</summary>
    public ScenarioBuilder ForEachSide(Action<ScenarioBuilder, SideId> declare)
    {
        ArgumentNullException.ThrowIfNull(declare);
        foreach (SideId side in Sides)
        {
            declare(this, side);
        }

        return this;
    }

    /// <summary>Puts a Bot in <paramref name="side"/>'s Seat.</summary>
    public ScenarioBuilder WithBot(SideId side)
    {
        if (!_botSides.Contains(side))
        {
            _botSides.Add(side);
        }

        return this;
    }

    /// <summary>Takes what fills the world out of it, for a stage that needs the ground (<see cref="OpenCountry"/>).</summary>
    public ScenarioBuilder InOpenCountry()
    {
        _isOpenCountry = true;
        return this;
    }

    /// <summary>Puts a Bot in every Seat.</summary>
    public ScenarioBuilder WithBots() => ForEachSide((builder, side) => builder.WithBot(side));

    /// <summary>Makes a fresh match from the declaration, stages it and hands it over with its runner and Bots.</summary>
    public StagedMatch Build()
    {
        MapSettings mapSettings = _mapSettings;
        MapGenerationRules mapRules = (_isOpenCountry ? OpenCountry.MapRules : TestMapRules.Shipped()) with { Format = Format };
        MatchDefinitions definitions = _definitions ?? ShippedDefinitions.For();
        if (_world is DefinitionId worldId)
        {
            MatchDefinitions all = _isOpenCountry ? OpenCountry.Definitions : ShippedDefinitions.Create();
            DefinitionId mode = all.ModeOrDefault(_mode).Id;
            EnvironmentRecord world = all.EnvironmentOrDefault(worldId);
            mapSettings = world.Fit(mapSettings, mode);
            world = world.PlayedIn(mode);
            mapRules = all.ModeOrDefault(_mode).ApplyTo(world.ApplyTo(mapRules));
            definitions = _definitions ?? all.ReachableBy(_factions, world.RawResources.Select(raw => raw.Good), mode, world);
        }

        if (_isOpenCountry)
        {
            definitions = OpenCountry.Clear(definitions);
        }

        definitions = _change?.Invoke(definitions) ?? definitions;
        GeneratedMap? map = _flatGround != null ? null : TestMaps.Generate(mapSettings, Seed, mapRules).Map
            ?? throw new InvalidOperationException($"Seed {Seed} made no {Format} Map.");
        MatchStartSettings settings = new(Format, Seed)
        {
            Mode = _mode,
            Environment = _world,
            Map = map,
            FogOfWar = _fogOfWar,
            EventSeed = _eventSeed,
            SidesKnowingEnemyHqs = Sides,
            Factions = [.. _factions],
        };
        if (_flatGround is (int width, int depth))
        {
            settings = settings with { MapSize = new Vector2(width, depth) };
        }

        if (_firstEvent is DefinitionId first)
        {
            MapEventsRecord events = definitions.ModeOrDefault(_mode).Events!;
            settings = settings with { EventSeed = Enumerable.Range(1, 5000).First(seed => events.Shuffled(_world!.Value, Format, seed)[0].Id == first) };
        }

        Match match = new(settings, definitions, StagedMatch.PathfinderFor(settings));
        foreach (Action<Match> step in _steps)
        {
            step(match);
        }

        List<MatchBot> bots = new();
        foreach (SideId side in Sides)
        {
            if (_botSides.Contains(side))
            {
                bots.Add(new MatchBot(side));
            }
        }

        return new StagedMatch(new MatchRunner(match, [.. _drivers.Select(driver => driver()), .. bots], record: false), bots, _drivers);
    }
}
