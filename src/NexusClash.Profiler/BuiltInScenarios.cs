using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Profiling;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;

namespace NexusClash.Profiler;

/// <summary>Built-in headless benchmark scenarios covering core simulation systems and stress cases.</summary>
public static partial class BuiltInScenarios
{
    private const int HashIntervalTicks = StateHashLog.DefaultIntervalTicks;

    /// <summary>All built-in scenarios in default execution order.</summary>
    public static IReadOnlyList<ProfileScenario> All { get; } =
    [
        new ProfileScenario(
            "bot_1v1",
            "1v1 Bot-vs-Bot on Standard 96x96 map with Fog, Observe and periodic state hashing",
            DefaultTicks: 1800,
            DefaultSeed: 4242,
            Run: (ticks, warmup, seed) => RunBotMatch("bot_1v1", "1v1 Bot-vs-Bot on Standard 96x96 map", MatchFormat.OneVsOne, ticks, warmup, seed)),
        new ProfileScenario(
            "bot_2v2",
            "2v2 Bot-vs-Bot on 128x128 map with Fog, Observe and periodic state hashing",
            DefaultTicks: 1200,
            DefaultSeed: 12,
            Run: (ticks, warmup, seed) => RunBotMatch("bot_2v2", "2v2 Bot-vs-Bot on 128x128 map", MatchFormat.TwoVsTwo, ticks, warmup, seed)),
        new ProfileScenario(
            "bot_ffa4",
            "4-side Free-for-All Bot-vs-Bot on 128x128 map with Fog, Observe and periodic state hashing",
            DefaultTicks: 1200,
            DefaultSeed: 31,
            Run: (ticks, warmup, seed) => RunBotMatch("bot_ffa4", "4-side FFA Bot-vs-Bot on 128x128 map", MatchFormat.FreeForAllFour, ticks, warmup, seed)),
        new ProfileScenario(
            "bot_economy",
            "4-side Free-for-All of the four Bot characters in Short Economy, measured from minute 8",
            DefaultTicks: 1800,
            DefaultSeed: 31,
            Run: (ticks, warmup, seed) => RunEconomyBots("bot_economy", "Short Economy with four Bots, from minute 8", MatchFormat.FreeForAllFour, ticks, warmup, seed)),
        new ProfileScenario(
            "bot_economy_1v1",
            "1v1 of two Bot characters in Short Economy, measured from minute 8, to compare with bot_1v1",
            DefaultTicks: 1800,
            DefaultSeed: 11,
            Run: (ticks, warmup, seed) => RunEconomyBots("bot_economy_1v1", "Short Economy with two Bots, from minute 8", MatchFormat.OneVsOne, ticks, warmup, seed)),
        new ProfileScenario(
            "combat_skirmish",
            "16v16 Combat robots, Turrets and Munitions Factories clashing across center",
            DefaultTicks: 600,
            DefaultSeed: 101,
            Run: (ticks, warmup, seed) => RunCombatSkirmish(ticks, warmup, seed)),
        new ProfileScenario(
            "navmesh_stress",
            "24v24 group moves with periodic building placement/demolition triggering DotRecast tile rebuilds",
            DefaultTicks: 600,
            DefaultSeed: 202,
            Run: (ticks, warmup, seed) => RunNavmeshStress(ticks, warmup, seed)),
        new ProfileScenario(
            "economy_workers",
            "1v1 economy with stations, factories, 12 gathering/building Workers per side and unit production",
            DefaultTicks: 900,
            DefaultSeed: 303,
            Run: (ticks, warmup, seed) => RunEconomyWorkers(ticks, warmup, seed)),
        new ProfileScenario(
            "assault",
            "1v1 late-game assault of the scenario catalogue: a Bot's army breaks into a base",
            DefaultTicks: 1800,
            DefaultSeed: StageScenarios.DefaultSeed,
            Run: (ticks, warmup, seed) => ExecuteMeasured("assault", "1v1 late-game assault", seed, ticks, warmup, 0, 0, StageScenarios.LateGameAssault(seed: seed).Build().Runner, onTick: null)),
        ManyTrees("deposits_100", LargeLongMatch.Mode, 100),
        ManyTrees("deposits_2000", LargeLongMatch.Mode, 2000),
        ManyTrees("deposits_100_economy", ManyDeposits.ShortEconomy, 100),
        ManyTrees("deposits_2000_economy", ManyDeposits.ShortEconomy, 2000),
        new ProfileScenario(
            "falling_trees",
            "2 Sides of 100 marching Units in Short Combat, where 24 of 2000 trees far apart fall in one tick, every 5 s",
            DefaultTicks: 900,
            DefaultSeed: StageScenarios.DefaultSeed,
            Run: (ticks, warmup, seed) => RunFallingTrees(ticks, warmup, seed)),
        InTheWoods("woods_idle", WoodWork.None),
        InTheWoods("woods_gathering", WoodWork.Gathering),
        InTheWoods("woods_clearing", WoodWork.Clearing),
        MarchingThroughTheWoods(),
        StumpsInTheWoods(),
        BotsInTheWoods("woods_bots", new DefinitionId("short_combat")),
        BotsInTheWoods("woods_bots_economy", ManyDeposits.ShortEconomy),
        BotsInTheWoods("woods_bots_long", LargeLongMatch.Mode),
        StormOverTheWoods(),
        .. LongMatches(),
    ];

    /// <summary>The same match with few or many trees, whose stumps are all due to come back in one tick that is measured.</summary>
    private static ProfileScenario ManyTrees(string name, DefinitionId mode, int count)
    {
        string description = $"2 Sides of 16 marching Units, 4 Workers and constant looks for a site among {count} trees, in {mode.Value}";
        return new ProfileScenario(name, description, DefaultTicks: 900, StageScenarios.DefaultSeed, (ticks, warmup, seed) =>
            ExecuteMeasured(name, description, seed, ticks, Math.Max(warmup, 900), 0, 0, ManyDeposits.Declare(mode, count, seed).Build().Runner, onTick: null));
    }

    private static ScenarioReport RunFallingTrees(int ticks, int warmup, int seed)
    {
        const int Every = 5 * TickRate.TicksPerSecond;
        MatchRunner runner = ManyDeposits.Declare(new DefinitionId("short_combat"), 2000, seed, marchers: 100).Build().Runner;
        return ExecuteMeasured("falling_trees", "2 Sides of 100 marching Units in Short Combat, 24 of 2000 trees fall at once", seed, ticks, Math.Max(warmup, 300), 0, 0, runner, onTick: tick =>
        {
            // Between two of the Orders to march, while everybody walks.
            if (tick % Every == Every / 2)
            {
                ManyDeposits.FellAtOnce(runner.Match, count: 24, round: tick / Every);
            }
        });
    }

    private static ScenarioReport RunBotMatch(
        string name,
        string description,
        MatchFormat format,
        int ticks,
        int warmup,
        int seed)
    {
        (Match match, double mapGenMs, double navInitMs) = CreateStandardMatch(seed, format);
        List<IOrderSource> bots = new();
        foreach (SideId side in MatchFormats.Sides(format))
        {
            bots.Add(new MatchBot(side));
        }

        MatchRunner runner = new(match, bots, record: false);
        return ExecuteMeasured(name, description, seed, ticks, warmup, mapGenMs, navInitMs, runner, onTick: null);
    }

    private static ScenarioReport RunEconomyBots(string name, string description, MatchFormat format, int ticks, int warmup, int seed)
    {
        string[] characters = ["miller", "shark", "gambler", "gossip"];
        DefinitionId clankers = new("clankers");
        Match match = StandardMatches.Create(seed, format, [.. MatchFormats.Sides(format).Select(_ => clankers)], mode: new DefinitionId("short_economy"));
        List<IOrderSource> bots = [.. MatchFormats.Sides(format).Select(side => new MatchBot(side, character: new DefinitionId(characters[(int)side])))];
        MatchRunner runner = new(match, bots, record: false);
        return ExecuteMeasured(name, description, seed, ticks, warmup + 8 * 60 * TickRate.TicksPerSecond, 0, 0, runner, onTick: null);
    }

    private static ScenarioReport RunCombatSkirmish(int ticks, int warmup, int seed)
    {
        (Match match, double mapGenMs, double navInitMs) = CreateStandardMatch(seed, MatchFormat.OneVsOne);
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, Amounts(500, 500, 500, 500, 2000));
        match.Goods.Deposit(SideId.Orange, GoodsContext.SideWide, Amounts(500, 500, 500, 500, 2000));

        Vector3 center = SampleOrFallback(match, Vector3.Zero, 10f);
        BuildingState cyanHq = match.GetBuilding(match.StartingHqOf(SideId.Cyan));
        BuildingState orangeHq = match.GetBuilding(match.StartingHqOf(SideId.Orange));

        PlaceNear(match, SideId.Cyan, new DefinitionId("munitions_factory"), Vector3.Lerp(cyanHq.Position, center, 0.35f));
        PlaceNear(match, SideId.Orange, new DefinitionId("munitions_factory"), Vector3.Lerp(orangeHq.Position, center, 0.35f));
        PlaceNear(match, SideId.Cyan, new DefinitionId("turret"), Vector3.Lerp(cyanHq.Position, center, 0.65f));
        PlaceNear(match, SideId.Orange, new DefinitionId("turret"), Vector3.Lerp(orangeHq.Position, center, 0.65f));

        List<EntityId> cyanSquad = SpawnSquad(match, SideId.Cyan, new DefinitionId("combat_robot"), Vector3.Lerp(cyanHq.Position, center, 0.55f), 16);
        List<EntityId> orangeSquad = SpawnSquad(match, SideId.Orange, new DefinitionId("combat_robot"), Vector3.Lerp(orangeHq.Position, center, 0.55f), 16);

        MatchRunner runner = new(match, Array.Empty<IOrderSource>(), record: false);
        return ExecuteMeasured(
            "combat_skirmish",
            "16v16 Combat robots, Turrets and Munitions Factories clashing across center",
            seed,
            ticks,
            warmup,
            mapGenMs,
            navInitMs,
            runner,
            onTick: tick =>
            {
                if (tick % 90 == 0)
                {
                    List<EntityId> liveCyan = LiveIds(match, cyanSquad);
                    List<EntityId> liveOrange = LiveIds(match, orangeSquad);
                    if (liveCyan.Count > 0)
                    {
                        match.Submit(SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.AttackMove, SideId.Cyan, liveCyan, center, 1.6f, 0.5f));
                    }

                    if (liveOrange.Count > 0)
                    {
                        match.Submit(SideId.Orange, MatchOrder.GroupMove(MatchOrderKind.AttackMove, SideId.Orange, liveOrange, center, 1.6f, 0.5f));
                    }
                }
            });
    }

    private static ScenarioReport RunNavmeshStress(int ticks, int warmup, int seed)
    {
        (Match match, double mapGenMs, double navInitMs) = CreateStandardMatch(seed, MatchFormat.OneVsOne);
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, Amounts(5000, 5000, 5000, 5000, 5000));
        match.Goods.Deposit(SideId.Orange, GoodsContext.SideWide, Amounts(5000, 5000, 5000, 5000, 5000));

        Vector3 center = SampleOrFallback(match, Vector3.Zero, 10f);
        BuildingState cyanHq = match.GetBuilding(match.StartingHqOf(SideId.Cyan));
        BuildingState orangeHq = match.GetBuilding(match.StartingHqOf(SideId.Orange));

        List<EntityId> cyanGroup = SpawnSquad(match, SideId.Cyan, new DefinitionId("combat_robot"), Vector3.Lerp(cyanHq.Position, center, 0.35f), 20);
        List<EntityId> orangeGroup = SpawnSquad(match, SideId.Orange, new DefinitionId("combat_robot"), Vector3.Lerp(orangeHq.Position, center, 0.35f), 20);
        Vector3 cyanTarget = SampleOrFallback(match, Vector3.Lerp(orangeHq.Position, center, 0.35f), 10f);
        Vector3 orangeTarget = SampleOrFallback(match, Vector3.Lerp(cyanHq.Position, center, 0.35f), 10f);

        Vector3[] buildSpots = FindValidPlacementSpots(match, SideId.Cyan, new DefinitionId("turret"), center, 8);
        EntityId activeObstacle = EntityId.None;
        int spotIndex = 0;

        MatchRunner runner = new(match, Array.Empty<IOrderSource>(), record: false);
        return ExecuteMeasured(
            "navmesh_stress",
            "24v24 group moves with periodic building placement/demolition triggering DotRecast tile rebuilds",
            seed,
            ticks,
            warmup,
            mapGenMs,
            navInitMs,
            runner,
            onTick: tick =>
            {
                if (tick % 60 == 0)
                {
                    bool forward = (tick / 60) % 2 == 0;
                    List<EntityId> liveCyan = LiveIds(match, cyanGroup);
                    List<EntityId> liveOrange = LiveIds(match, orangeGroup);
                    if (liveCyan.Count > 0)
                    {
                        match.Submit(SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, liveCyan, forward ? cyanTarget : orangeTarget, 1.6f, 0.5f));
                    }

                    if (liveOrange.Count > 0)
                    {
                        match.Submit(SideId.Orange, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Orange, liveOrange, forward ? orangeTarget : cyanTarget, 1.6f, 0.5f));
                    }
                }

                if (tick % 30 == 15 && buildSpots.Length > 0)
                {
                    if (!activeObstacle.IsNone && match.TryGetBuilding(activeObstacle, out BuildingState existing) && existing.IsAlive)
                    {
                        match.Submit(SideId.Cyan, MatchOrder.ForBuilding(MatchOrderKind.Demolish, SideId.Cyan, activeObstacle));
                        activeObstacle = EntityId.None;
                    }
                    else
                    {
                        Vector3 spot = buildSpots[spotIndex % buildSpots.Length];
                        spotIndex++;
                        PlacementCheck check = match.CheckPlacement(SideId.Cyan, new DefinitionId("turret"), spot);
                        if (check.IsValid)
                        {
                            activeObstacle = match.AddBuilding(SideId.Cyan, new DefinitionId("turret"), check.Placement);
                        }
                    }
                }
            });
    }

    private static ScenarioReport RunEconomyWorkers(int ticks, int warmup, int seed)
    {
        (Match match, double mapGenMs, double navInitMs) = CreateStandardMatch(seed, MatchFormat.OneVsOne);
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, Amounts(400, 400, 200, 200, 200));
        match.Goods.Deposit(SideId.Orange, GoodsContext.SideWide, Amounts(400, 400, 200, 200, 200));

        List<EntityId> factories = new();
        foreach (SideId side in MatchFormats.Sides(MatchFormat.OneVsOne))
        {
            BuildingState hq = match.GetBuilding(match.StartingHqOf(side));
            List<EntityId> workers = new();
            foreach (UnitState unit in match.Units)
            {
                if (unit.Side == side && unit.Gathering != null)
                {
                    workers.Add(unit.Id);
                }
            }

            workers.AddRange(SpawnSquad(match, side, new DefinitionId("worker"), hq.Position, 8));

            EntityId woodStation = PlaceStationNearDeposit(match, side, new DefinitionId("wood"), new DefinitionId("wood_station"), hq.Position);
            EntityId oreStation = PlaceStationNearDeposit(match, side, new DefinitionId("ore"), new DefinitionId("ore_station"), hq.Position);
            EntityId crystalStation = PlaceStationNearDeposit(match, side, new DefinitionId("crystal"), new DefinitionId("crystal_station"), hq.Position);
            PlaceNear(match, side, new DefinitionId("metal_factory"), hq.Position + new Vector3(6f, 0f, 0f));
            PlaceNear(match, side, new DefinitionId("munitions_factory"), hq.Position + new Vector3(-6f, 0f, 0f));
            EntityId robotFactory = PlaceNear(match, side, new DefinitionId("robot_factory"), hq.Position + new Vector3(0f, 0f, 6f));
            if (!robotFactory.IsNone)
            {
                factories.Add(robotFactory);
            }

            EntityId[] stations = [woodStation, oreStation, crystalStation];
            for (int i = 0; i < workers.Count; i++)
            {
                EntityId station = stations[i % stations.Length];
                if (!station.IsNone)
                {
                    match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.AssignWorker, side, [workers[i]], station));
                }
            }
        }

        MatchRunner runner = new(match, Array.Empty<IOrderSource>(), record: false);
        return ExecuteMeasured(
            "economy_workers",
            "1v1 economy with stations, factories, 12 gathering/building Workers per side and unit production",
            seed,
            ticks,
            warmup,
            mapGenMs,
            navInitMs,
            runner,
            onTick: tick =>
            {
                if (tick % 120 == 0)
                {
                    foreach (EntityId factory in factories)
                    {
                        if (match.TryGetBuilding(factory, out BuildingState state) && state.IsAlive)
                        {
                            match.Submit(state.Side, MatchOrder.EnqueueUnit(state.Side, factory, new DefinitionId("combat_robot")));
                        }
                    }
                }
            });
    }

    private static ScenarioReport ExecuteMeasured(
        string name,
        string description,
        int seed,
        int ticks,
        int warmup,
        double mapGenMs,
        double navInitMs,
        MatchRunner runner,
        Action<int>? onTick)
    {
        Match match = runner.Match;
        var viewer = Viewer.Of(SideId.Cyan);

        for (int i = 0; i < warmup; i++)
        {
            onTick?.Invoke(i);
            runner.Step();
            Observer.Observe(match, viewer);
        }

        SimulationProfiler profiler = new(ticks);
        match.Profiler = profiler;

        for (int i = 0; i < ticks; i++)
        {
            onTick?.Invoke(warmup + i);
            runner.Step();
            Observer.Observe(match, viewer);
            if ((i + 1) % HashIntervalTicks == 0)
            {
                match.ComputeStateHash();
            }
        }

        SimulationProfileSnapshot snapshot = profiler.Snapshot();
        match.Profiler = null;
        ulong finalHash = match.ComputeStateHash();
        int liveUnits = 0;
        foreach (UnitState unit in match.Units)
        {
            if (unit.IsAlive)
            {
                liveUnits++;
            }
        }

        int liveBuildings = 0;
        foreach (BuildingState building in match.Buildings)
        {
            if (building.IsAlive)
            {
                liveBuildings++;
            }
        }

        return ScenarioReport.FromSnapshot(
            name,
            description,
            seed,
            warmup,
            mapGenMs,
            navInitMs,
            liveUnits,
            liveBuildings,
            finalHash,
            snapshot) with
        { States = MeasureStates(runner, viewer) };
    }

    private static (Match Match, double MapGenMs, double NavInitMs) CreateStandardMatch(int seed, MatchFormat format)
    {
        MapGenerationRules rules = TestMapRules.Shipped() with { Format = format };
        MapSettings settings = format == MatchFormat.OneVsOne
            ? TestMapSettings.Default
            : TestMapSettings.Standard(MapShape.Square, 128, 128);

        long mapStart = Stopwatch.GetTimestamp();
        GeneratedMap map = MapGenerator.Generate(settings, seed, rules).Map
            ?? throw new InvalidOperationException($"Seed {seed} made no {format} Map.");
        double mapGenMs = Stopwatch.GetElapsedTime(mapStart).TotalMilliseconds;

        long navStart = Stopwatch.GetTimestamp();
        DotRecastPathfinder pathfinder = new(map.Terrain);
        double navInitMs = Stopwatch.GetElapsedTime(navStart).TotalMilliseconds;

        MatchStartSettings start = new(format, seed)
        {
            Map = map,
            SidesKnowingEnemyHqs = MatchFormats.Sides(format),
        };
        MatchDefinitions definitions = ShippedDefinitions.For();
        return (new Match(start, definitions, pathfinder), mapGenMs, navInitMs);
    }

    private static Vector3 SampleOrFallback(Match match, Vector3 point, float radius)
    {
        return match.TrySampleNavMesh(point, radius, out Vector3 sampled) ? sampled : point;
    }

    private static List<EntityId> SpawnSquad(Match match, SideId side, DefinitionId definition, Vector3 origin, int count)
    {
        List<EntityId> ids = new(count);
        for (int i = 0; i < count; i++)
        {
            double angle = (i / (double)Math.Max(1, count)) * Math.PI * 2.0;
            float ring = 2.5f + ((i / 8) * 2.2f);
            Vector3 desired = origin + new Vector3((float)(Math.Cos(angle) * ring), 0f, (float)(Math.Sin(angle) * ring));
            Vector3 at = SampleOrFallback(match, desired, 6f);
            at.Y = match.GroundHeightAt(at);
            ids.Add(match.SpawnUnit(side, definition, at));
        }

        return ids;
    }

    private static EntityId PlaceNear(Match match, SideId side, DefinitionId definition, Vector3 anchor)
    {
        for (int ring = 0; ring < 6; ring++)
        {
            float radius = ring * 3.5f;
            int steps = ring == 0 ? 1 : 12;
            for (int step = 0; step < steps; step++)
            {
                double angle = (step / (double)steps) * Math.PI * 2.0;
                Vector3 candidate = anchor + new Vector3((float)(Math.Cos(angle) * radius), 0f, (float)(Math.Sin(angle) * radius));
                PlacementCheck check = match.CheckPlacement(side, definition, candidate);
                if (check.IsValid)
                {
                    return match.AddBuilding(side, definition, check.Placement);
                }
            }
        }

        return EntityId.None;
    }

    private static EntityId PlaceStationNearDeposit(
        Match match,
        SideId side,
        DefinitionId good,
        DefinitionId stationDef,
        Vector3 hqPosition)
    {
        DepositState? nearest = null;
        float bestDist = float.MaxValue;
        foreach (DepositState deposit in match.Deposits)
        {
            if (deposit.Good != good || deposit.IsDepleted)
            {
                continue;
            }

            float dist = Vector3.DistanceSquared(deposit.Position, hqPosition);
            if (dist < bestDist)
            {
                bestDist = dist;
                nearest = deposit;
            }
        }

        return nearest == null ? EntityId.None : PlaceNear(match, side, stationDef, nearest.Position);
    }

    private static Vector3[] FindValidPlacementSpots(
        Match match,
        SideId side,
        DefinitionId definition,
        Vector3 anchor,
        int maxCount)
    {
        List<Vector3> spots = new(maxCount);
        for (int ring = 1; ring <= 6 && spots.Count < maxCount; ring++)
        {
            float radius = ring * 4f;
            for (int step = 0; step < 12 && spots.Count < maxCount; step++)
            {
                double angle = (step / 12.0) * Math.PI * 2.0;
                Vector3 candidate = anchor + new Vector3((float)(Math.Cos(angle) * radius), 0f, (float)(Math.Sin(angle) * radius));
                PlacementCheck check = match.CheckPlacement(side, definition, candidate);
                if (check.IsValid)
                {
                    spots.Add(check.Position);
                }
            }
        }

        return spots.ToArray();
    }

    private static List<EntityId> LiveIds(Match match, List<EntityId> ids)
    {
        List<EntityId> live = new(ids.Count);
        foreach (EntityId id in ids)
        {
            if (match.TryGetUnit(id, out UnitState unit) && unit.IsAlive)
            {
                live.Add(id);
            }
        }

        return live;
    }

    private static GoodAmounts Amounts(int wood, int ore, int crystal, int metal, int ammo) =>
    [
        new GoodAmount(new DefinitionId("wood"), wood),
        new GoodAmount(new DefinitionId("ore"), ore),
        new GoodAmount(new DefinitionId("crystal"), crystal),
        new GoodAmount(new DefinitionId("metal"), metal),
        new GoodAmount(new DefinitionId("ammo"), ammo),
    ];
}
