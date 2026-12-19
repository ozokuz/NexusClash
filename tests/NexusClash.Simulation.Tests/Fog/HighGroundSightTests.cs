using System.Numerics;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Fog;

/// <summary>
/// High-ground Sight: Robots and buildings cannot see across a Cliff onto a higher level, High
/// ground sees down, a Ramp is no Cliff, and firing down from High ground reveals the shooter to
/// its target's Team for the tuned time.
/// </summary>
public sealed class HighGroundSightTests
{
    [Fact]
    public void LowRobotsAndBuildingsCannotSeeAcrossACliffUntilAFriendReachesTheLevel()
    {
        Match match = OnTwoLevels();
        MapTerrain terrain = match.Map!.Terrain;
        EntityId lowRobot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, terrain.OnGround(new Vector3(-4f, 0f, -10f)));
        EntityId highRobot = match.SpawnRobot(SideId.Orange, TestMatches.Worker, terrain.OnGround(new Vector3(4f, 0f, -10f)));
        EntityId lowTurret = match.AddBuilding(SideId.Cyan, TestMatches.Turret, terrain.OnGround(new Vector3(-4f, 0f, 12f)));
        EntityId highTurret = match.AddBuilding(SideId.Orange, TestMatches.Turret, terrain.OnGround(new Vector3(4f, 0f, 12f)));
        TestMatches.RunTicks(match, 1);

        MatchView cyan = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        Assert.False(cyan.Sees(highRobot));
        Assert.False(cyan.Sees(highTurret));
        Assert.Equal(VisibilityState.Unexplored, match.Fog.CellAt(SideId.Cyan, terrain.OnGround(new Vector3(4f, 0f, -10f))));
        MatchView orange = Observer.Observe(match, Viewer.Of(SideId.Orange));
        Assert.True(orange.Sees(lowRobot));
        Assert.True(orange.Sees(lowTurret));

        match.PlaceRobot(lowRobot, terrain.OnGround(new Vector3(2f, 0f, -10f)), 0f);
        TestMatches.RunTicks(match, 1);

        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Sees(highRobot));
        Assert.Equal(VisibilityState.Visible, match.Fog.CellAt(SideId.Cyan, terrain.OnGround(new Vector3(4f, 0f, -10f))));
    }

    [Fact]
    public void ARampIsNoCliff()
    {
        Match match = OnTwoLevels();
        MapTerrain terrain = match.Map!.Terrain;
        MapRamp ramp = terrain.Ramps[0];
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, ramp.BottomLanding(terrain));
        EntityId atTheTop = match.SpawnRobot(SideId.Orange, TestMatches.Worker, ramp.TopLanding(terrain));
        TestMatches.RunTicks(match, 1);

        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Sees(atTheTop));
    }

    [Fact]
    public void OnlyHigherTargetsAreHiddenAcrossACliff()
    {
        GeneratedMap map = TestElevationMaps.RidgeMap();
        Match match = new(new MatchStartSettings(MatchFormat.OneVsOne, 1) { Map = map }, TestMatches.Definitions(), new DotRecastPathfinder(map.Terrain));
        MapTerrain terrain = map.Terrain;

        // A low Combat robot looks over the ridge: low ground beyond it is in sight, the ridge's two levels are not.
        match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, terrain.OnGround(new Vector3(-5f, 0f, 0f)));
        EntityId lowBeyond = match.SpawnRobot(SideId.Orange, TestMatches.Worker, terrain.OnGround(new Vector3(5f, 0f, 0f)));
        EntityId onLevelOne = match.SpawnRobot(SideId.Orange, TestMatches.Worker, terrain.OnGround(new Vector3(-1f, 0f, 3f)));
        EntityId onLevelTwo = match.SpawnRobot(SideId.Orange, TestMatches.Worker, terrain.OnGround(new Vector3(1f, 0f, -3f)));

        // A Combat robot on level 1 sees down past the higher level 2 but not onto it.
        match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, terrain.OnGround(new Vector3(-1.5f, 0f, 20f)));
        EntityId lowPastTop = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, terrain.OnGround(new Vector3(6f, 0f, 20f)));
        EntityId onTop = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, terrain.OnGround(new Vector3(1f, 0f, 24f)));
        TestMatches.RunTicks(match, 1);

        MatchView cyan = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        Assert.True(cyan.Sees(lowBeyond));
        Assert.True(match.Fog.IsVisible(SideId.Cyan, terrain.OnGround(new Vector3(5f, 0f, 0f))));
        Assert.False(cyan.Sees(onLevelOne));
        Assert.False(cyan.Sees(onLevelTwo));
        Assert.False(match.Fog.IsVisible(SideId.Cyan, terrain.OnGround(new Vector3(1f, 0f, -3f))));

        MatchView orange = Observer.Observe(match, Viewer.Of(SideId.Orange));
        Assert.True(orange.Sees(lowPastTop));
        Assert.False(orange.Sees(onTop));
    }

    [Fact]
    public void AHighTurretFiringDownIsRevealedUntilTheTunedTimeRunsOutAfterItStops()
    {
        Match match = OnTwoLevels();
        MapTerrain terrain = match.Map!.Terrain;
        match.Goods.Deposit(SideId.Orange, GoodsContext.SideWide, GoodType.Ammo, 10);
        EntityId target = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, terrain.OnGround(new Vector3(-3f, 0f, 12f)));
        EntityId turret = match.AddBuilding(SideId.Orange, TestMatches.Turret, terrain.OnGround(new Vector3(3f, 0f, 12f)));
        Assert.False(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Sees(turret));

        Assert.True(TestMatches.RunUntil(match, () => match.Fog.IsVisibleTo(SideId.Cyan, turret), 1f));
        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Sees(turret));
        Assert.True(match.Fog.CanTarget(SideId.Cyan, turret));

        // With its target gone it stops firing, or each shot would reveal it again.
        match.DamageRobot(target, match.GetRobot(target).Hp);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Sees(turret));

        TestMatches.RunTicks(match, (int)(1.1f * TickRate.TicksPerSecond));
        Assert.False(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Sees(turret));
        Assert.False(match.Fog.CanTarget(SideId.Cyan, turret));
    }

    /// <summary>
    /// A 1v1 match with Fog of war on the two-level Map, on the shipped definitions: Workers see 10 m,
    /// Turrets 12 m, and a High-ground shooter is revealed for 2 s.
    /// </summary>
    private static Match OnTwoLevels()
    {
        GeneratedMap map = TestElevationMaps.TwoLevelMap();
        return new Match(new MatchStartSettings(MatchFormat.OneVsOne, 1) { Map = map }, ShippedDefinitions.Create(), new DotRecastPathfinder(map.Terrain));
    }
}
