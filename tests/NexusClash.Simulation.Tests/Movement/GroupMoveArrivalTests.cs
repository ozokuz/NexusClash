using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Movement;

/// <summary>
/// On a generated map, every Unit of a group move gets to its spot and stops: none is left
/// pressing forever against Units that arrived first, around the HQ or across the map. Past
/// buildings, through gaps between them and in the open, a group loses little time blocked: a Unit
/// counts as blocked on a tick when it covers less than a quarter of its speed along its remaining path.
/// </summary>
public sealed class GroupMoveArrivalTests
{
    private const int SettleSeconds = 30;

    // Measured after #47: at most 0.33 s in all (20 Units) and one tick for any one Unit, in every one of these moves.
    private const float TotalBlockedSeconds = 0.4f;
    private const float WorstBlockedSeconds = 0.1f;

    /// <summary>How long a group may take through a one-cell gap. Measured: 12.5 s at worst for 20 Units (before #47, up to ~50 s).</summary>
    private const float GapSeconds = 15f;

    [Fact]
    public void EveryUnitOfAGroupMoveArrivesAndStops()
    {
        Match match = TestMatches.OnGeneratedMap();
        Vector3 cyanHq = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
        Vector3 orangeHq = match.GetBuilding(match.StartingHqOf(SideId.Orange)).Position;

        // Past the HQ, from its west side to its east side.
        List<EntityId> aroundHq = [];
        for (int i = 0; i < 6; i++)
        {
            aroundHq.Add(Spawn(match, cyanHq + new Vector3(-6f, 0f, -1.5f + (i * 0.9f))));
        }

        Assert.True(match.TrySampleNavMesh(cyanHq + new Vector3(7f, 0f, 0f), 4f, out Vector3 pastHq));
        Assert.True(TestOrders.Move(match, SideId.Cyan, [.. aroundHq], pastHq).Succeeded);
        TestMatches.RunTicks(match, SettleSeconds * TickRate.TicksPerSecond);
        AssertAllStopped(match, aroundHq, "around the HQ");

        // A bigger group across the map, the opening Workers included.
        List<EntityId> acrossMap = [.. Observer.Observe(match, Viewer.Of(SideId.Cyan)).Units.Where(r => r.Side == SideId.Cyan).Select(r => r.Id)];
        for (int i = 0; i < 10; i++)
        {
            acrossMap.Add(Spawn(match, cyanHq + new Vector3(4f + (i % 5 * 1.2f), 0f, 4f + (i / 5 * 1.2f))));
        }

        Assert.True(TestOrders.Move(match, SideId.Cyan, [.. acrossMap], Vector3.Lerp(cyanHq, orangeHq, 0.75f)).Succeeded);
        TestMatches.RunTicks(match, SettleSeconds * 2 * TickRate.TicksPerSecond);
        AssertAllStopped(match, acrossMap, "across the map");
    }

    /// <summary>An army's Order once made some 500 searches in one tick, 30 ms and more on the largest Map.</summary>
    [Fact]
    public void AnArmysOrderSearchesForOnePathForEachUnit()
    {
        GeneratedMap map = TestMaps.Generate(TestMapSettings.Default, 4242, OpenCountry.MapRules).Map!;
        CountingPathfinder paths = new(TestMaps.Pathfinder(map.Terrain));
        Match match = new(new MatchStartSettings(MatchFormat.OneVsOne, 4242) { Map = map, FogOfWar = false }, TestMatches.Definitions(), paths);
        Vector3 hq = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
        List<EntityId> army = [];
        for (int i = 0; i < 26; i++)
        {
            army.Add(Spawn(match, hq + new Vector3(4f + (i % 6 * 1.2f), 0f, 4f + (i / 6 * 1.2f))));
        }

        // The HQs enter the navmesh in the first tick.
        match.Step();
        paths.Searches = 0;
        Assert.Equal(army.Count, TestOrders.Move(match, SideId.Cyan, [.. army], Vector3.Zero, MatchOrderKind.AttackMove).Accepted);

        // One more for a Unit that the others push off its path at once.
        Assert.InRange(paths.Searches, 1, army.Count * 3 / 2);
    }

    /// <summary>What a group's Order takes from the parts of the navmesh is what a search for each Unit finds, with roads to prefer and a yard that Rail-bed closes.</summary>
    [Fact]
    public void AGroupGetsTheWaysASearchForEachUnitFinds()
    {
        Match match = TestRoads.BeginAtOnce();
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, [new(TestRoads.Steel, 1000), new(TestColonies.Planks, 1000)]);
        TestRoads.Lay(match, RoadKind.Dirt, new Vector3(-25f, 0f, -12f), new Vector3(25f, 0f, -12f));
        TestRoads.Lay(match, RoadKind.RailBed, new Vector3(0f, 0f, 0f), new Vector3(8f, 0f, 8f));
        TestRoads.Lay(match, RoadKind.RailBed, new Vector3(8f, 0f, 8f), new Vector3(0f, 0f, 0f));
        TestRoads.WaitForRails(match);
        UnitState[] units = [.. new[] { new Vector3(4f, 0f, 4f), new Vector3(5f, 0f, 3f), new Vector3(-20f, 0f, -11f), new Vector3(14f, 0f, 6f) }
            .Select(at => match.GetUnit(match.SpawnUnit(SideId.Cyan, StageScenarios.CombatRobot, at)))];
        GroupWalk walk = new(match);
        System.Random random = new(3);
        (int reached, int unreached) = (0, 0);
        for (int i = 0; i < 300; i++)
        {
            bool isNear = i % 3 == 0;
            Vector3 target = isNear ? new Vector3(random.NextSingle() * 10f - 1f, 0f, random.NextSingle() * 10f - 1f)
                : new Vector3((random.NextSingle() * 70f) - 35f, 0f, (random.NextSingle() * 70f) - 35f);
            foreach (UnitState unit in units)
            {
                bool expected = unit.Mover.TryValidateDestination(match, target, out Vector3 place, out Vector3[]? path);

                Assert.Equal(expected, walk.CanReach(unit, target, out Vector3 found));
                if (expected)
                {
                    Assert.Equal((place, path!), (found, walk.PathTo(unit, found)), (a, b) => a.Item1 == b.Item1 && a.Item2.SequenceEqual(b.Item2));
                    reached++;
                }
                else
                {
                    unreached++;
                }
            }
        }

        Assert.True(reached > 100 && unreached > 100, $"{reached} reached, {unreached} not.");
    }

    /// <summary>
    /// Dense woods hold many clearings that nobody can walk to. An army's Order once searched the whole Map for each of them and each Unit, and the game stood still
    /// for a second (#334). A clearing still counts as reached when the way ends close enough beside it.
    /// </summary>
    [Fact]
    public void AGroupSearchesForHardlyAnyWayToClearingsThatAreCutOffInTheWoods()
    {
        DefinitionId mode = new("short_combat");
        EnvironmentRecord world = FilledMaps.Definitions.Environments.First(environment => environment.Id == new DefinitionId("forest_world"));
        FilledMaps.Case woods = new(world, mode, "woods", world.Fit(TestMapSettings.Standard(MapShape.Square, 128, 128) with { FillDensity = FillDensity.Dense }, mode), MatchFormat.OneVsOne, 12);
        GeneratedMap map = woods.Make(out string problem) ?? throw new System.InvalidOperationException(problem);
        CountingPathfinder paths = new(TestMaps.Pathfinder(map.Terrain));
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 12) { Environment = world.Id, Mode = mode, Map = map, FogOfWar = false };
        Match match = new(settings, FilledMaps.Definitions, paths);
        Vector3 hq = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
        UnitState unit = match.GetUnit(Spawn(match, hq + new Vector3(5f, 0f, 5f)));
        match.Step();

        // A yard round the HQ with a fence so thin that who stands outside is as good as at a spot just inside.
        const float half = 4f;
        foreach ((Vector3 side, int id) in ((Vector3, int)[])[(Vector3.UnitX, 1), (-Vector3.UnitX, 2), (Vector3.UnitZ, 3), (-Vector3.UnitZ, 4)])
        {
            paths.SetFootprint(new EntityId(100_000 + id), new NavFootprint(hq + (side * half), side.X != 0f ? new Vector2(0.25f, 2f * half) : new Vector2(2f * half, 0.25f)));
        }

        paths.ApplyChanges();
        GroupWalk walk = new(match);
        System.Random random = new(3);
        (int cutOff, int besideIt, int searches) = (0, 0, 0);
        for (int i = 0; i < 1500; i++)
        {
            float reach = i % 5 == 0 ? half : 60f;
            Vector3 target = (reach == half ? hq : Vector3.Zero) + new Vector3(((random.NextSingle() * 2f) - 1f) * reach, 0f, ((random.NextSingle() * 2f) - 1f) * reach);
            bool expected = unit.Mover.TryValidateDestination(match, target, out Vector3 place, out _);
            paths.Searches = 0;

            Assert.Equal((expected, place), (walk.CanReach(unit, target, out Vector3 found), found));
            bool isElsewhere = walk.PlaceFor(unit, target) is Vector3 spot && paths.IslandAt(spot) != paths.IslandAt(unit.Position);
            cutOff += isElsewhere && !expected ? 1 : 0;
            besideIt += isElsewhere && expected ? 1 : 0;
            searches += expected ? 0 : paths.Searches;
        }

        Assert.True(cutOff > 50 && besideIt > 0, $"{cutOff} cut off, {besideIt} reached from beside.");
        Assert.True(searches < cutOff / 4, $"{searches} searches for {cutOff} spots that are cut off.");
    }

    [Fact]
    public void AGroupFlowsThroughAGapBetweenBuildingsWithoutUnitsStandingStuck()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(0f, 0f, -3.5f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(0f, 0f, 3.5f));
        List<EntityId> group = [];
        for (int i = 0; i < 20; i++)
        {
            group.Add(match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-10f - (i % 4 * 1.2f), 0f, -2f + (i / 4 * 1.2f))));
        }

        Assert.Equal(group.Count, TestOrders.Move(match, [.. group], new Vector3(10f, 0f, 0f)).Accepted);

        AssertHardlyBlocked(match, SecondsStuck(match, group, SettleSeconds));
    }

    [Fact]
    public void AGroupMovingPastAnHqGoesRoundItWideInsteadOfInSingleFile()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestMatches.Hq, Vector3.Zero);

        Dictionary<EntityId, float> blocked = MoveBlock(match, new Vector3(-10f, 0f, -2f), new Vector3(10f, 0f, 0f));
        AssertHardlyBlocked(match, blocked);
    }

    [Fact]
    public void AGroupMovingInTheOpenLosesNoTimeToAvoidance()
    {
        Match match = TestMatches.OnFlatGround();

        Dictionary<EntityId, float> blocked = MoveBlock(match, new Vector3(-10f, 0f, -2f), new Vector3(10f, 0f, 0f));
        AssertHardlyBlocked(match, blocked);
    }

    [Fact]
    public void AGroupFlowsThroughAOneCellGapBetweenFlushBuildings()
    {
        Match match = GapLayouts.WithAOneCellGap();

        Dictionary<EntityId, float> blocked = MoveBlock(match, new Vector3(-8f, 0f, -2f), new Vector3(8f, 0f, 0f), units: 8);
        AssertHardlyBlocked(match, blocked);
    }

    [Theory]
    [InlineData(6, -4f)]
    [InlineData(6, -3f)]
    [InlineData(6, -2f)]
    [InlineData(6, -1f)]
    [InlineData(6, 0f)]
    [InlineData(12, -4f)]
    [InlineData(12, -3f)]
    [InlineData(12, -2f)]
    [InlineData(12, -1f)]
    [InlineData(12, 0f)]
    [InlineData(20, -4f)]
    [InlineData(20, -3f)]
    [InlineData(20, -2f)]
    [InlineData(20, -1f)]
    [InlineData(20, 0f)]
    public void AGroupOfAnySizeGetsThroughAOneCellGapWhereverItStarts(int units, float startZ)
    {
        Match match = GapLayouts.WithAOneCellGap();
        List<EntityId> group = GapLayouts.SpawnBlock(match, new Vector3(-8f, 0f, startZ), units);
        Assert.Equal(group.Count, TestOrders.Move(match, [.. group], new Vector3(8f, 0f, 0f)).Accepted);

        bool arrived = TestMatches.RunUntil(match, () => group.All(id => !match.GetUnit(id).Mover.IsMoving), GapSeconds);

        Assert.True(arrived, $"after {GapSeconds} s, {group.Count(id => match.GetUnit(id).Mover.IsMoving)} of {units} Units were still on the way");
        Assert.All(group, id => Assert.True(match.GetUnit(id).Position.X > 2f, $"Unit {id.Value} stopped at {match.GetUnit(id).Position}, short of the gap's far end"));
    }

    [Fact]
    public void AGroupMovesAlongAWallOfThreeFlushBuildings()
    {
        Match match = TestMatches.OnFlatGround();
        foreach (float x in (float[])[-4f, 0f, 4f])
        {
            match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(x, 0f, 0f));
        }

        Dictionary<EntityId, float> blocked = MoveBlock(match, new Vector3(-10f, 0f, 2.6f), new Vector3(10f, 0f, 4f));
        AssertHardlyBlocked(match, blocked);
    }

    /// <summary>Moves a block (<see cref="GapLayouts.SpawnBlock"/>) to <paramref name="goal"/> and returns how long each Unit was blocked on the way.</summary>
    private static Dictionary<EntityId, float> MoveBlock(Match match, Vector3 front, Vector3 goal, int units = 20)
    {
        List<EntityId> group = GapLayouts.SpawnBlock(match, front, units);
        Assert.Equal(group.Count, TestOrders.Move(match, [.. group], goal).Accepted);
        return SecondsStuck(match, group, SettleSeconds);
    }

    /// <summary>Every Unit arrived, with next to no time blocked for the group or any one Unit.</summary>
    private static void AssertHardlyBlocked(Match match, Dictionary<EntityId, float> blocked)
    {
        string measured = $"{blocked.Values.Sum():0.00} s blocked in all, worst Unit {blocked.Values.Max():0.00} s";
        Assert.All(blocked.Keys, id => Assert.False(match.GetUnit(id).Mover.IsMoving, $"Unit {id.Value} never arrived ({measured})"));
        Assert.True(blocked.Values.Sum() < TotalBlockedSeconds, measured);
        Assert.True(blocked.Values.Max() < WorstBlockedSeconds, measured);
    }

    /// <summary>
    /// Runs until every Unit of <paramref name="group"/> has stopped, or <paramref name="maxSeconds"/>,
    /// and returns how long each spent stuck: moving, yet covering under a quarter of its speed along
    /// what is left of its path.
    /// </summary>
    private static Dictionary<EntityId, float> SecondsStuck(Match match, List<EntityId> group, int maxSeconds)
    {
        var stuckTicks = group.ToDictionary(id => id, _ => 0);
        var left = group.ToDictionary(id => id, id => PathLeft(match.GetUnit(id)));
        for (int tick = 0; tick < maxSeconds * TickRate.TicksPerSecond && group.Any(id => match.GetUnit(id).Mover.IsMoving); tick++)
        {
            TestMatches.RunTicks(match, 1);
            foreach (EntityId id in group)
            {
                UnitState unit = match.GetUnit(id);
                if (!unit.Mover.IsMoving)
                {
                    continue;
                }

                float now = PathLeft(unit);
                if (left[id] - now < unit.Speed * 0.25f / TickRate.TicksPerSecond)
                {
                    stuckTicks[id]++;
                }

                left[id] = now;
            }
        }

        return stuckTicks.ToDictionary(pair => pair.Key, pair => pair.Value / (float)TickRate.TicksPerSecond);
    }

    private static float PathLeft(UnitState unit)
    {
        Vector3 at = unit.Position;
        float length = 0f;
        foreach (Vector3 waypoint in unit.Mover.RemainingPath)
        {
            length += FlatDistance(at, waypoint);
            at = waypoint;
        }

        return length + FlatDistance(at, unit.Mover.Destination);
    }

    private static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    private static EntityId Spawn(Match match, Vector3 near)
    {
        Assert.True(match.TrySampleNavMesh(near, 4f, out Vector3 at));
        return match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, at);
    }

    private static void AssertAllStopped(Match match, List<EntityId> group, string move)
    {
        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        foreach (EntityId id in group)
        {
            Assert.True(view.TryGetUnit(id, out UnitView unit));
            Assert.False(unit.IsMoving, $"Unit {id.Value} is still moving {move}, at {unit.Position}");
        }
    }
}
