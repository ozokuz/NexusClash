using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;

namespace NexusClash.Profiler;

/// <summary>Matches in the woods of the largest Map: what it costs that many Workers choose their trees, for a Station or on an Order to clear the ground, and that fighters see and march there.</summary>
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
            IReadOnlyList<FillWay> ways = match.Map!.Fill!.Ways;
            List<(SideId Side, List<EntityId> Units, IReadOnlyList<Vector3> Way)> squads = [];
            foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
            {
                for (int i = 0; i < MarchersPerSide / SquadSize; i++)
                {
                    IReadOnlyList<Vector3> way = ways[i % ways.Count].Points;
                    int at = (int)((i + 0.5f) * SquadSize / MarchersPerSide * way.Count);
                    squads.Add((side, SpawnSquad(match, side, new DefinitionId("combat_robot"), way[at], SquadSize), way));
                }
            }

            const int TurnEvery = 20 * TickRate.TicksPerSecond;
            return ExecuteMeasured("woods_marching", description, seed, ticks, warmup, mapGenMs, navInitMs, new MatchRunner(match, Array.Empty<IOrderSource>(), record: false), onTick: tick =>
            {
                if (tick % TurnEvery != 0)
                {
                    return;
                }

                for (int i = 0; i < squads.Count; i++)
                {
                    (SideId side, List<EntityId> units, IReadOnlyList<Vector3> way) = squads[i];
                    bool isOutward = ((tick / TurnEvery) + i) % 2 == 0;
                    match.Submit(side, MatchOrder.GroupMove(MatchOrderKind.Move, side, [.. units.Where(id => match.TryGetUnit(id, out UnitState unit) && unit.IsAlive)], way[isOutward ? way.Count - 3 : 2], -1f, 1f));
                }
            });
        });
    }

    /// <summary>A Short Combat match on the largest Map of a world with a fill, as dense as it gets.</summary>
    private static (Match Match, double MapGenMs, double NavInitMs) CreateWoods(int seed)
    {
        const MatchFormat Format = MatchFormat.OneVsOne;
        DefinitionId clankers = new("clankers");
        MatchDefinitions catalogue = FilledMaps.Definitions;
        EnvironmentRecord world = catalogue.Environments.First(environment => environment.Fills.Any(fill => fill.IsGathered));
        MapSettings settings = world.Fit(TestMapSettings.Standard(MapShape.Square, 192, 192) with { FillDensity = FillDensity.Dense });
        long start = Stopwatch.GetTimestamp();
        GeneratedMap map = MapGenerator.Generate(settings, seed, world.ApplyTo(TestMapRules.Shipped()) with { Format = Format }).Map ?? throw new InvalidOperationException($"Seed {seed} made no Map.");
        double mapGenMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        start = Stopwatch.GetTimestamp();
        MatchStartSettings started = new(Format, seed) { Environment = world.Id, Map = map, Factions = [clankers, clankers] };
        Match match = new(started, catalogue.ReachableBy([clankers, clankers], world.GoodsOn(settings), catalogue.ModeOrDefault(null).Id, world), new DotRecastPathfinder(map.Terrain));
        return (match, mapGenMs, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
}
