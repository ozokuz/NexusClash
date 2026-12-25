using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>How large a <see cref="LargeLongMatch"/> is.</summary>
internal sealed record LargeLongMatchSize
{
    /// <summary>The Units of each Side, half of which walk to and fro as haulers would. Its Carts come on top.</summary>
    public int Units { get; init; } = 80;

    /// <summary>The stand-ins for Carts of each Side.</summary>
    public int Carts { get; init; } = 15;

    /// <summary>True when Dirt and Paved roads with a Rail-bed among them run through every Capital, about a thousand cells each.</summary>
    public bool HasRoads { get; init; }

    /// <summary>True when every fighter attacks towards the middle of the Map; else they stand by their HQ.</summary>
    public bool IsBattle { get; init; }
}

/// <summary>
/// The most a Long match may have to carry (#166): four Capitals on the largest Map, with Cliffs and Obstacles. Half of
/// each Side's Units walk between its buildings without a rest, as haulers would, a few gather and the others fight.
/// Haulers and Carts don't exist yet, so Workers with Move orders stand in for both. A Cart's stand-in goes round
/// its base one cell per Move, which costs more than a Cart that needs no path will.
/// </summary>
internal static class LargeLongMatch
{
    public static readonly DefinitionId Mode = new("long_combined");
    public static readonly DefinitionId Forest = new("forest_world");
    public static readonly DefinitionId MineralPlanet = new("mineral_planet");

    private static readonly DefinitionId _worker = new("worker");
    private const int Gatherers = 14;

    /// <summary>What stands in a Capital besides the Stations; what the world has no work for is left out.</summary>
    private static readonly DefinitionId[] _capital =
    [
        .. ((string[])[
            "metal_factory", "robot_factory", "munitions_factory", "switch_room", "turret", "turret", "turret", "sawmill", "sawmill", "stone_saw",
            "brickworks", "toolmaker", "farm", "farm", "boar_pen", "cookhouse", "bakery", "paste_vats", "weaver", "glassworks", "apothecary",
            "parts_workshop", "instrument_maker", "steelworks", "engine_works", "core_foundry", "ice_melter", "still",
        ]).Select(id => new DefinitionId(id)),
    ];

    /// <summary>The Raw resources each Side has a Station for, where the world has them.</summary>
    private static readonly DefinitionId[] _gathered = [.. ((string[])["wood", "petrified_wood", "ore", "crystal", "stone"]).Select(id => new DefinitionId(id))];

    /// <summary>The largest Map the generator makes, with raised ground and Obstacles.</summary>
    public static MapSettings Map => TestMapSettings.Standard(MapShape.Square, TestMapRules.Shipped().MaxMapSide, TestMapRules.Shipped().MaxMapSide)
        with
    { ElevationLevels = 2, ElevationCoverage = 30, ObstacleDensity = 15 };

    public static ScenarioBuilder Declare(MatchFormat format, int seed, LargeLongMatchSize size, DefinitionId? world = null)
    {
        var builder = ScenarioBuilder.OnGeneratedMap(seed, format);
        return builder.WithMapSettings(Map).InMode(Mode).InWorld(world ?? Forest)
            .ForEachSide((b, side) => b
                .WithStep(match => FillStockpile(match, side))
                .WithStep(match => BuildCapital(match, side))
                .WithUnits(side, StageScenarios.CombatRobot, (size.Units / 2) - Gatherers)
                .WithStep(match => AddWorkers(match, side, (size.Units / 2) + Gatherers + size.Carts)))
            .WithDriver(() => new Traffic(size));
    }

    /// <summary>What the Map generator makes of <paramref name="settings"/> for such a match, past every cache.</summary>
    public static MapGenerationResult GenerateMap(MapSettings settings, MatchFormat format, int seed, DefinitionId world)
    {
        EnvironmentRecord environment = ShippedDefinitions.Create().EnvironmentOrDefault(world);
        MapGenerationRules rules = environment.PlayedIn(Mode).ApplyTo(TestMapRules.Shipped()) with { Format = format };
        return MapGenerator.Generate(environment.Fit(settings, Mode), seed, rules);
    }

    private static void FillStockpile(Match match, SideId side) =>
        ScenarioStaging.SetGoods(match, side, [.. match.Definitions.Goods.Select(good => new GoodAmount(good.Id, 5000))]);

    private static void BuildCapital(Match match, SideId side)
    {
        FactionRecord faction = match.FactionOf(side);
        foreach (DefinitionId good in _gathered.Where(good => match.Deposits.Any(deposit => deposit.Good == good)))
        {
            ScenarioStaging.AddStation(match, side, good, workers: 0);
        }

        foreach (DefinitionId building in _capital.Where(faction.CanPlace))
        {
            ScenarioStaging.AddNearHq(match, side, building, finished: true, reach: 70f);
        }
    }

    /// <summary>A net of roads every 16 m round the HQ. What stands in the way leaves a gap.</summary>
    private static void LayRoads(Match match, SideId side, IOrderSink sink)
    {
        const int reach = 40;
        BuildGrid grid = match.BuildGrid;
        grid.TryCellAt(match.GetBuilding(match.StartingHqOf(side)).Position, out int middleX, out int middleZ);
        for (int along = -reach; along <= reach; along += 16)
        {
            RoadKind kind = along == -8 ? RoadKind.RailBed : along % 32 == 8 ? RoadKind.Paved : RoadKind.Dirt;
            sink.Submit(side, MatchOrder.PlaceRoad(side, kind, Within(-reach, along), Within(reach, along)));
            sink.Submit(side, MatchOrder.PlaceRoad(side, along == -8 ? RoadKind.Paved : kind, Within(along, -reach), Within(along, reach)));
        }

        (int X, int Z) Within(int x, int z) => (Math.Clamp(middleX + x, 0, grid.CellsX - 1), Math.Clamp(middleZ + z, 0, grid.CellsZ - 1));
    }

    /// <summary>Fills <paramref name="side"/>'s Workers up to <paramref name="count"/>, and sends the first ones gathering.</summary>
    private static void AddWorkers(Match match, SideId side, int count)
    {
        int have = match.Units.Count(unit => unit.Side == side && unit.Gathering != null);
        ScenarioStaging.SpawnNearHq(match, side, _worker, count - have, loaded: false, side);
        EntityId[] workers = [.. match.Units.Where(unit => unit.Side == side && unit.Gathering != null).Take(Gatherers).Select(unit => unit.Id)];
        BuildingState[] stations = [.. match.Buildings.Where(building => building.Side == side && match.Definitions.GetBuilding(building.Definition).StationGood != null)];
        for (int i = 0; i < stations.Length; i++)
        {
            EntityId[] crew = [.. workers.Where((_, index) => index % stations.Length == i)];
            match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.AssignWorker, side, crew, stations[i].Id));
        }
    }

    /// <summary>
    /// Gives the haulers, Carts and fighters of every Side their next Order whenever they have carried out the last.
    /// Like a Bot's, what it remembers is not match state.
    /// </summary>
    private sealed class Traffic(LargeLongMatchSize size) : IOrderSource
    {
        private const float StoppingDistance = 0.4f;
        private const int CartLoopReach = 14;
        private const int AttackEveryTicks = 90;

        /// <summary>From this tick on each Side sees its base, where alone its roads are there at once.</summary>
        private const int FogHasLifted = 5;

        private readonly List<Walker> _walkers = [];
        private readonly List<(SideId Side, EntityId[] Units)> _armies = [];
        private bool _isReady;

        public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
        {
            if (phase != MatchOrderPhase.BetweenTicks)
            {
                return;
            }

            if (!_isReady)
            {
                _isReady = true;
                foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
                {
                    Plan(match, side);
                }
            }

            if (size.HasRoads && match.Tick == FogHasLifted)
            {
                foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
                {
                    LayRoads(match, side, sink);
                }
            }

            foreach (Walker walker in _walkers)
            {
                if (match.TryGetUnit(walker.Unit, out UnitState unit) && unit.IsAlive && !unit.Mover.IsMoving)
                {
                    walker.Stop = (walker.Stop + 1) % walker.Stops.Length;
                    sink.Submit(walker.Side, MatchOrder.GroupMove(MatchOrderKind.Move, walker.Side, [walker.Unit], walker.Stops[walker.Stop], 0f, StoppingDistance));
                }
            }

            if (size.IsBattle && match.Tick % AttackEveryTicks == 0)
            {
                foreach ((SideId side, EntityId[] units) in _armies)
                {
                    EntityId[] alive = [.. units.Where(id => match.TryGetUnit(id, out UnitState unit) && unit.IsAlive)];
                    if (alive.Length > 0)
                    {
                        sink.Submit(side, MatchOrder.GroupMove(MatchOrderKind.AttackMove, side, alive, Vector3.Zero, 1.6f, 0.5f));
                    }
                }
            }
        }

        private void Plan(Match match, SideId side)
        {
            UnitState[] workers = [.. match.Units.Where(unit => unit.Side == side && unit.Gathering != null).Skip(Gatherers)];
            Vector3[] doors = [.. match.Buildings.Where(building => building.Side == side).Select(building => DoorOf(match, building)).OfType<Vector3>()];
            Vector3[] loop = CartLoop(match, side);
            int haulers = size.Units / 2;
            for (int i = 0; i < haulers; i++)
            {
                // Far enough apart in the list that neighbours don't all walk the same way.
                Vector3[] ends = [doors[i % doors.Length], doors[(i + 1 + (i * 5 % (doors.Length - 1))) % doors.Length]];
                _walkers.Add(new Walker(side, workers[i].Id, ends));
            }

            for (int i = 0; i < size.Carts; i++)
            {
                _walkers.Add(new Walker(side, workers[haulers + i].Id, loop) { Stop = i * loop.Length / size.Carts });
            }

            _armies.Add((side, [.. match.Units.Where(unit => unit.Side == side && unit.Definition == StageScenarios.CombatRobot).Select(unit => unit.Id)]));
        }

        private static Vector3? DoorOf(Match match, BuildingState building)
        {
            Vector3 door = building.Position + new Vector3(0f, 0f, (building.Footprint.Y * 0.5f) + 0.8f);
            return match.TrySampleNavMesh(door, 1f, out Vector3 sampled) ? sampled : null;
        }

        /// <summary>The cells of a square road round the HQ, without those something stands on or that lie on another level.</summary>
        private static Vector3[] CartLoop(Match match, SideId side)
        {
            Vector3 hq = match.GetBuilding(match.StartingHqOf(side)).Position;
            const int reach = CartLoopReach;
            List<Vector3> loop = [];
            for (int i = 0; i < 8 * reach; i++)
            {
                int along = (i % (2 * reach)) - reach;
                Vector3 offset = (i / (2 * reach)) switch
                {
                    0 => new Vector3(along, 0f, -reach),
                    1 => new Vector3(reach, 0f, along),
                    2 => new Vector3(-along, 0f, reach),
                    _ => new Vector3(-reach, 0f, -along),
                };
                Vector3 cell = hq + offset;
                if (MathF.Abs(match.GroundHeightAt(cell) - hq.Y) < 0.1f && match.TrySampleNavMesh(cell, 0.3f, out Vector3 sampled))
                {
                    loop.Add(sampled);
                }
            }

            return [.. loop];
        }

        private sealed class Walker(SideId side, EntityId unit, Vector3[] stops)
        {
            public SideId Side { get; } = side;
            public EntityId Unit { get; } = unit;
            public Vector3[] Stops { get; } = stops;
            public int Stop { get; set; }
        }
    }
}
