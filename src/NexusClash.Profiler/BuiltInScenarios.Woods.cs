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

namespace NexusClash.Profiler;

/// <summary>Many Workers who live off the woods of the largest Map: what it costs that they choose their trees.</summary>
public static partial class BuiltInScenarios
{
    private const int WoodStationsPerSide = 6;

    /// <summary>The same stations in the same woods, with or without anybody at work there: 60 Workers stand by them where none gather.</summary>
    private static ProfileScenario InTheWoods(string name, int workersPerStation)
    {
        string description = workersPerStation > 0
            ? $"2 Sides of {WoodStationsPerSide} Wood Stations with {workersPerStation} Workers each on the largest Map, 60 % of it woods"
            : $"The same Map, Stations and Workers, who stand idle";
        return new ProfileScenario(name, description, DefaultTicks: 1800, DefaultSeed: 12, (ticks, warmup, seed) => RunInTheWoods(name, description, workersPerStation, ticks, warmup, seed));
    }

    private static ScenarioReport RunInTheWoods(string name, string description, int workersPerStation, int ticks, int warmup, int seed)
    {
        const MatchFormat Format = MatchFormat.OneVsOne;
        DefinitionId clankers = new("clankers");
        DefinitionId station = new("wood_station");
        MatchDefinitions catalogue = FilledMaps.Definitions;
        EnvironmentRecord world = catalogue.Environments.First(environment => environment.Fills.Any(fill => fill.IsGathered));
        MapSettings settings = world.Fit(TestMapSettings.Standard(MapShape.Square, 192, 192) with { FillDensity = FillDensity.Dense });
        long start = Stopwatch.GetTimestamp();
        GeneratedMap map = MapGenerator.Generate(settings, seed, world.ApplyTo(TestMapRules.Shipped()) with { Format = Format }).Map ?? throw new InvalidOperationException($"Seed {seed} made no Map.");
        double mapGenMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        start = Stopwatch.GetTimestamp();
        MatchStartSettings started = new(Format, seed) { Environment = world.Id, Map = map, Factions = [clankers, clankers] };
        Match match = new(started, catalogue.ReachableBy([clankers, clankers], world.GoodsOn(settings), catalogue.ModeOrDefault(null).Id, world), new DotRecastPathfinder(map.Terrain));
        double navInitMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

        BuildingRecord record = match.Definitions.GetBuilding(station);
        foreach (SideId side in MatchFormats.Sides(Format))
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
                if (isFree && sites.All(site => Vector3.Distance(site, check.Position) > 20f) && match.TryValidateDestination(walker, check.Position - (towards * -2.5f), out _, out _, 1.2f))
                {
                    sites.Add(check.Position);
                    EntityId built = match.AddBuilding(side, station, check.Position);
                    IReadOnlyList<EntityId> workers = SpawnSquad(match, side, new DefinitionId("worker"), check.Position, 10);
                    if (workersPerStation > 0)
                    {
                        match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.AssignWorker, side, [.. workers.Take(workersPerStation)], built));
                    }
                }

                if (sites.Count == WoodStationsPerSide)
                {
                    break;
                }
            }
        }

        return ExecuteMeasured(name, description, seed, ticks, warmup, mapGenMs, navInitMs, new MatchRunner(match, Array.Empty<IOrderSource>(), record: false), onTick: null);
    }
}
