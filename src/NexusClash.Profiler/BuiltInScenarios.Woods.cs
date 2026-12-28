using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Profiler;

/// <summary>Matches in the woods of the largest Map: what it costs that many Workers choose their trees, for a Station or on an Order to clear the ground, that fighters see and march there, and that Bots think there.</summary>
public static partial class BuiltInScenarios
{
    private const int WoodStationsPerSide = 6;

    private const int WorkersPerWoodStation = 10;

    private const int MarchersPerSide = 100;

    private const int SquadSize = 10;

    private enum WoodWork
    {
        None,
        Gathering,

        /// <summary>Everybody clears the whole Map, on one Order for each Side.</summary>
        Clearing,
    }

    /// <summary>The same Stations and Workers in the same woods, whatever they do there.</summary>
    private static ProfileScenario InTheWoods(string name, WoodWork work)
    {
        string description = $"2 Sides of {WoodStationsPerSide} Wood Stations with {WorkersPerWoodStation} Workers each on the largest Map, 60 % of it woods" + work switch
        {
            WoodWork.Gathering => "",
            WoodWork.Clearing => ", all told to clear the whole of it",
            _ => ", who stand idle",
        };
        return new ProfileScenario(name, description, DefaultTicks: 1800, DefaultSeed: 12, (ticks, warmup, seed) => RunInTheWoods(name, description, work, ticks, warmup, seed));
    }

    private static ScenarioReport RunInTheWoods(string name, string description, WoodWork work, int ticks, int warmup, int seed)
    {
        DefinitionId station = new("wood_station");
        (Match match, double mapGenMs, double navInitMs) = CreateWoods(seed);
        BuildingRecord record = match.Definitions.GetBuilding(station);
        foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
        {
            Vector3 hq = match.GetBuilding(match.StartingHqOf(side)).Position;
            EntityId walker = match.Units.First(unit => unit.Side == side).Id;
            List<Vector3> sites = [];
            foreach (DepositState tree in match.Deposits.Where(deposit => deposit.Fill != null).OrderBy(tree => Vector3.Distance(tree.Position, hq)).ThenBy(tree => tree.Id))
            {
                var towards = Vector3.Normalize((hq - tree.Position) with { Y = 0f });
                BuildPlacement place = match.BuildGrid.Near(record, tree.Position + (towards * 5f));
                PlacementCheck check = match.CheckPlacement(side, station, place);
                bool isFree = check.Rejection is PlacementRejection.None or PlacementRejection.InsufficientResources or PlacementRejection.InFogOfWar;
                if (isFree && !match.NeedsClearing(side, station, place) && sites.All(site => Vector3.Distance(site, check.Position) > 20f) && match.TryValidateDestination(walker, check.Position - (towards * -2.5f), out _, out _, 1.2f))
                {
                    sites.Add(check.Position);
                    EntityId built = match.AddBuilding(side, station, check.Position);
                    IReadOnlyList<EntityId> workers = SpawnSquad(match, side, new DefinitionId("worker"), check.Position, WorkersPerWoodStation);
                    if (work == WoodWork.Gathering)
                    {
                        match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.AssignWorker, side, [.. workers], built));
                    }
                }

                if (sites.Count == WoodStationsPerSide)
                {
                    break;
                }
            }
        }

        if (work == WoodWork.Clearing)
        {
            foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
            {
                match.Submit(side, MatchOrder.Clear(side, [.. match.Units.Where(unit => unit.Side == side).Select(unit => unit.Id)], new ClearArea(Vector3.Zero, match.Map!.Size.X * 0.5f, match.Map.Size.Y * 0.5f, 0)));
            }
        }

        return ExecuteMeasured(name, description, seed, ticks, warmup, mapGenMs, navInitMs, new MatchRunner(match, Array.Empty<IOrderSource>(), record: false), onTick: null);
    }

    /// <summary>Many fighters who see and march through the ways of the same woods, from one HQ to the other and back.</summary>
    private static ProfileScenario MarchingThroughTheWoods()
    {
        string description = $"2 Sides of {MarchersPerSide} fighters who march in squads along the ways of the largest Map, 60 % of it woods";
        return new ProfileScenario("woods_marching", description, DefaultTicks: 1800, DefaultSeed: 12, (ticks, warmup, seed) =>
        {
            (Match match, double mapGenMs, double navInitMs) = CreateWoods(seed);
            Action<int> march = MarchersIn(match, new DefinitionId("combat_robot"));
            return ExecuteMeasured("woods_marching", description, seed, ticks, warmup, mapGenMs, navInitMs, new MatchRunner(match, Array.Empty<IOrderSource>(), record: false), onTick: march);
        });
    }

    /// <summary>As many who march where half of the wood was felled at once: all of its stumps want to come back in the same moment, and those who march walk over many of them.</summary>
    private static ProfileScenario StumpsInTheWoods()
    {
        const string Name = "woods_growing_back";
        string description = $"2 Sides of {MarchersPerSide} Workers who march through the largest Map in Short Economy, where half of the trees fell at once: their shoots come after 20 s and the trees after 80 s";
        return new ProfileScenario(Name, description, DefaultTicks: 2700, DefaultSeed: 12, (ticks, warmup, seed) =>
        {
            MatchDefinitions shipped = FilledMaps.Definitions;
            MatchDefinitions quick = shipped.With(modes: [.. shipped.Modes.Select(mode => mode.DepositGrowth is DepositGrowthRecord growth ? mode with { DepositGrowth = growth with { ReturnSeconds = 80f } } : mode)]);
            (Match match, double mapGenMs, double navInitMs) = CreateWoods(seed, MatchFormat.OneVsOne, new DefinitionId("short_economy"), [new("clankers"), new("clankers")], quick);
            Action<int> march = MarchersIn(match, new DefinitionId("worker"));
            foreach (DepositState tree in match.Deposits.Where(deposit => deposit.Fill != null && deposit.Id.Value / 2 % 2 == 0))
            {
                match.ExtractFromDeposit(tree.Id, int.MaxValue);
            }

            // By then what fell has left the navmesh.
            return ExecuteMeasured(Name, description, seed, ticks, Math.Max(warmup, 300), mapGenMs, navInitMs, new MatchRunner(match, Array.Empty<IOrderSource>(), record: false), onTick: march);
        });
    }

    /// <summary>Puts squads of both Sides along the ways of <paramref name="match"/>. What is returned sends them to the other end and back, once called in every tick.</summary>
    private static Action<int> MarchersIn(Match match, DefinitionId unit)
    {
        IReadOnlyList<FillWay> ways = match.Map!.Fill!.Ways;
        List<(SideId Side, List<EntityId> Units, IReadOnlyList<Vector3> Way)> squads = [];
        foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
        {
            for (int i = 0; i < MarchersPerSide / SquadSize; i++)
            {
                IReadOnlyList<Vector3> way = ways[i % ways.Count].Points;
                int at = (int)((i + 0.5f) * SquadSize / MarchersPerSide * way.Count);
                squads.Add((side, SpawnSquad(match, side, unit, way[at], SquadSize), way));
            }
        }

        const int TurnEvery = 20 * TickRate.TicksPerSecond;
        return tick =>
        {
            if (tick % TurnEvery != 0)
            {
                return;
            }

            for (int i = 0; i < squads.Count; i++)
            {
                (SideId side, List<EntityId> units, IReadOnlyList<Vector3> way) = squads[i];
                bool isOutward = ((tick / TurnEvery) + i) % 2 == 0;
                match.Submit(side, MatchOrder.GroupMove(MatchOrderKind.Move, side, [.. units.Where(id => match.TryGetUnit(id, out UnitState marcher) && marcher.IsAlive)], way[isOutward ? way.Count - 3 : 2], -1f, 1f));
            }
        };
    }

    /// <summary>Four Bots who find their way, build and gather in the same woods, once each has a base.</summary>
    private static ProfileScenario BotsInTheWoods(string name, DefinitionId mode)
    {
        const int Minutes = 6;
        string description = $"4 Bots in {mode} on the largest Map, 60 % of it woods, from minute {Minutes}";
        return new ProfileScenario(name, description, DefaultTicks: 1800, DefaultSeed: 12, (ticks, warmup, seed) =>
        {
            (Match match, double mapGenMs, double navInitMs, List<IOrderSource> bots) = CreateBotWoods(seed, mode);
            return ExecuteMeasured(name, description, seed, ticks, warmup + (Minutes * 60 * TickRate.TicksPerSecond), mapGenMs, navInitMs, new MatchRunner(match, bots, record: false), onTick: null);
        });
    }

    /// <summary>One of the strongest Storms over the same four Bots in Long Combined, from just before it breaks until just after it, when the wind of the next one is known.</summary>
    private static ProfileScenario StormOverTheWoods()
    {
        const int Seconds = 170;
        const int StormNumber = 11;
        const string Name = "woods_storm";
        string description = $"A whole Storm at full strength over 4 Bots in {LargeLongMatch.Mode} on the largest Map, 60 % of it woods, at minute 6";
        return new ProfileScenario(Name, description, DefaultTicks: Seconds * TickRate.TicksPerSecond, DefaultSeed: 12, (ticks, warmup, seed) =>
        {
            int before = warmup + (6 * 60 * TickRate.TicksPerSecond);
            (Match match, double mapGenMs, double navInitMs, List<IOrderSource> bots) = CreateBotWoods(seed, LargeLongMatch.Mode);
            return ExecuteMeasured(Name, description, seed, ticks, before, mapGenMs, navInitMs, new MatchRunner(match, bots, record: false), onTick: tick =>
            {
                if (tick == before)
                {
                    match.StageWeather(WeatherPhase.Omen, secondsLeft: 10f, StormNumber);
                }
            });
        });
    }

    private static (Match Match, double MapGenMs, double NavInitMs, List<IOrderSource> Bots) CreateBotWoods(int seed, DefinitionId mode)
    {
        const MatchFormat Format = MatchFormat.FreeForAllFour;
        (Match match, double mapGenMs, double navInitMs) = CreateWoods(seed, Format, mode, [new("clankers"), new("elarans"), new("clankers"), new("elarans")]);
        return (match, mapGenMs, navInitMs, [.. MatchFormats.Sides(Format).Select(side => new MatchBot(side))]);
    }

    /// <summary>A Short Combat match for two on the largest Map of a world with a fill, as dense as it gets.</summary>
    private static (Match Match, double MapGenMs, double NavInitMs) CreateWoods(int seed) => CreateWoods(seed, MatchFormat.OneVsOne, new DefinitionId("short_combat"), [new("clankers"), new("clankers")]);

    private static (Match Match, double MapGenMs, double NavInitMs) CreateWoods(int seed, MatchFormat format, DefinitionId mode, DefinitionId[] factions, MatchDefinitions? definitions = null)
    {
        MatchDefinitions catalogue = definitions ?? FilledMaps.Definitions;
        EnvironmentRecord world = catalogue.Environments.First(environment => environment.Fills.Any(fill => fill.IsGathered));
        MapSettings settings = world.Fit(TestMapSettings.Standard(MapShape.Square, 192, 192) with { FillDensity = FillDensity.Dense }, mode);
        long start = Stopwatch.GetTimestamp();
        GeneratedMap map = MapGenerator.Generate(settings, seed, catalogue.ModeOrDefault(mode).ApplyTo(world.PlayedIn(mode).ApplyTo(TestMapRules.Shipped())) with { Format = format }).Map ?? throw new InvalidOperationException($"Seed {seed} made no Map.");
        double mapGenMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        start = Stopwatch.GetTimestamp();
        MatchStartSettings started = new(format, seed) { Environment = world.Id, Mode = mode, Map = map, Factions = factions, SidesKnowingEnemyHqs = MatchFormats.Sides(format) };
        Match match = new(started, catalogue.ReachableBy(factions, world.PlayedIn(mode).GoodsOn(settings), mode, world), new DotRecastPathfinder(map.Terrain));
        return (match, mapGenMs, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
}
