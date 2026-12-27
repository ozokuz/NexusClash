using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Fog;

public sealed class FogOfWarTests
{
    private static readonly Vector3 _west = new(-10f, 0f, 0f);
    private static readonly Vector3 _east = new(10f, 0f, 0f);

    [Fact]
    public void AUnitsSightShowsCellsAndLeavesThemExploredWhenItMovesOn()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _west);

        match.Fog.Refresh();
        Assert.Equal(VisibilityState.Visible, match.Fog.CellAt(SideId.Cyan, _west + new Vector3(5f, 0f, 0f)));
        Assert.Equal(VisibilityState.Unexplored, match.Fog.CellAt(SideId.Cyan, _east));
        Assert.Equal(VisibilityState.Unexplored, match.Fog.CellAt(SideId.Orange, _west));

        TestOrders.WalkTo(match, worker, _east);
        match.Fog.Refresh();
        Assert.Equal(VisibilityState.Explored, match.Fog.CellAt(SideId.Cyan, _west));
        Assert.Equal(VisibilityState.Visible, match.Fog.CellAt(SideId.Cyan, _east));
    }

    [Fact]
    public void AnEnemyIsSeenWithinSightRangeOfItsEdgeAndHiddenBeyond()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _west);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _west + new Vector3(10.3f, 0f, 0f));

        // Sight 10 m reaches the enemy's 0.45 m edge.
        Assert.True(match.Fog.IsVisibleTo(SideId.Cyan, enemy));
        Assert.True(match.Fog.CanTarget(SideId.Cyan, enemy));

        TestOrders.WalkTo(match, enemy, _east);
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, enemy));
        Assert.False(match.Fog.CanTarget(SideId.Cyan, enemy));
        Assert.True(match.Fog.IsVisibleTo(SideId.Orange, enemy));
    }

    [Fact]
    public void ACliffBlocksSightUphillButNotDownhill()
    {
        Match match = OnStep();
        Vector3 low = new(-3f, 0f, 0f);
        Vector3 high = new(3f, MapTerrain.LevelHeight, 0f);
        EntityId below = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, low);
        EntityId above = match.SpawnUnit(SideId.Orange, TestMatches.Worker, high);

        match.Fog.Refresh();

        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, above));
        Assert.True(match.Fog.IsVisibleTo(SideId.Orange, below));
        Assert.NotEqual(VisibilityState.Visible, match.Fog.CellAt(SideId.Cyan, high));
        Assert.Equal(VisibilityState.Visible, match.Fog.CellAt(SideId.Orange, low));
    }

    [Fact]
    public void AlliesShareSightAndADefeatedSideKeepsItsTeamsView()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true, format: MatchFormat.TwoVsTwo);
        SideId ally = MatchFormats.AlliesOf(MatchFormat.TwoVsTwo, SideId.Cyan)[1];
        SideId enemySide = MatchFormats.EnemiesOf(MatchFormat.TwoVsTwo, SideId.Cyan)[0];
        // Cyan holds nothing: it is Defeated, its ally still plays.
        match.SpawnUnit(ally, TestMatches.Worker, _west);
        EntityId enemy = match.SpawnUnit(enemySide, TestMatches.Worker, _west + new Vector3(4f, 0f, 0f));

        match.Fog.Refresh();

        Assert.Same(match.Fog.TeamOf(SideId.Cyan), match.Fog.TeamOf(ally));
        Assert.True(match.Fog.IsVisible(SideId.Cyan, _west));
        Assert.True(match.Fog.IsVisibleTo(SideId.Cyan, enemy));
        Assert.Equal(VisibilityState.Visible, match.Fog.CellAt(SideId.Cyan, _west));
        Assert.Equal(VisibilityState.Unexplored, match.Fog.CellAt(enemySide, _east));
    }

    [Fact]
    public void AConstructionSiteSeesOnlyItsShortSiteRangeUntilItIsFinished()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.Station, _west, underConstruction: true);
        // 6 m from the site's centre: 4 m past its edge, beyond the 3 m site range, within the Station's 8 m.
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _west + new Vector3(6f, 0f, 0f));
        TestMatches.RunTicks(match, 1);
        Assert.False(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Sees(enemy));

        EntityId builder = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _west + new Vector3(-3f, 0f, 0f));
        Assert.True(TestOrders.Submit(match, MatchOrderKind.Build, SideId.Cyan, [builder], site).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(site).IsUnderConstruction, 20f));
        TestOrders.WalkTo(match, builder, new Vector3(-14f, 0f, -14f));

        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Sees(enemy));
    }

    [Fact]
    public void WhatAnAllyExploredAndFoundStaysKnownToTheWholeTeam()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true, format: MatchFormat.TwoVsTwo);
        SideId ally = MatchFormats.AlliesOf(MatchFormat.TwoVsTwo, SideId.Cyan)[1];
        SideId enemySide = MatchFormats.EnemiesOf(MatchFormat.TwoVsTwo, SideId.Cyan)[0];
        EntityId station = match.AddBuilding(enemySide, TestMatches.OreStation, _east);
        match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _west);
        EntityId scout = match.SpawnUnit(ally, TestMatches.Worker, _east + new Vector3(-4f, 0f, 0f));
        TestMatches.RunTicks(match, 1);

        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Sees(station));
        Assert.True(match.Fog.CanTarget(SideId.Cyan, station));

        TestDamage.Destroy(match, scout);
        TestMatches.RunTicks(match, 1);

        MatchView cyan = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        Assert.True(cyan.TryGetBuilding(station, out BuildingView remembered));
        Assert.True(remembered.IsRemembered);
        Assert.Equal(VisibilityState.Explored, match.Fog.CellAt(SideId.Cyan, _east));
        Assert.True(match.Fog.HasDiscovered(ally, station));
    }

    [Fact]
    public void AFoundDepositKeepsTheYieldLastSeenWhileOutOfSight()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId deposit = match.AddDeposit(ShippedGoods.Wood, _west + new Vector3(3f, 0f, 0f), 50);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _west);
        TeamFog cyan = match.Fog.TeamOf(SideId.Cyan);

        match.Fog.Refresh();
        Assert.True(cyan.HasDiscoveredDeposit(deposit));
        Assert.False(match.Fog.TeamOf(SideId.Orange).HasDiscoveredDeposit(deposit));

        TestOrders.WalkTo(match, worker, _east);
        match.ExtractFromDeposit(deposit, 20);
        match.Fog.Refresh();

        Assert.False(match.Fog.IsDepositVisible(SideId.Cyan, deposit));
        Assert.True(cyan.HasDiscoveredDeposit(deposit));
        Assert.True(cyan.TryGetLastSeenYield(deposit, out int lastSeen));
        Assert.Equal(50, lastSeen);

        TestOrders.WalkTo(match, worker, _west);
        match.Fog.Refresh();
        Assert.True(cyan.TryGetLastSeenYield(deposit, out lastSeen));
        Assert.Equal(30, lastSeen);
    }

    [Fact]
    public void ADepositSeenRunningDryIsRememberedEmpty()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId deposit = match.AddDeposit(ShippedGoods.Wood, _west + new Vector3(3f, 0f, 0f), 50);
        match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _west);
        TeamFog cyan = match.Fog.TeamOf(SideId.Cyan);

        match.Fog.Refresh();
        match.ExtractFromDeposit(deposit, 50);
        match.Fog.Refresh();

        Assert.True(cyan.TryGetLastSeenYield(deposit, out int lastSeen));
        Assert.Equal(0, lastSeen);
    }

    [Fact]
    public void AnEnemyBuildingDestroyedOutOfSightIsRememberedUntilItsSpotIsSeenAgain()
    {
        // A third Side destroys it, so Cyan never sees it go.
        Match match = TestMatches.OnFlatGround(fogOfWar: true, format: MatchFormat.FreeForAllThree);
        SideId third = MatchFormats.Sides(MatchFormat.FreeForAllThree)[2];
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, _west + new Vector3(6f, 0f, 0f));
        Vector3 stood = match.GetBuilding(station).Position;
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _west);

        match.Fog.Refresh();
        TestOrders.WalkTo(match, worker, _east + new Vector3(4f, 0f, 0f));
        match.Fog.Refresh();

        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, station));
        Assert.True(match.Fog.HasDiscovered(SideId.Cyan, station));
        Assert.Contains(station, match.Fog.TeamOf(SideId.Cyan).DiscoveredBuildings);

        TestDamage.Destroy(match, station, from: _west + new Vector3(6f, 0f, 5f), by: third);
        match.Fog.Refresh();
        TeamFog cyan = match.Fog.TeamOf(SideId.Cyan);
        Assert.Contains(station, cyan.DiscoveredBuildings);
        Assert.True(cyan.TryGetRememberedBuilding(station, out RememberedBuilding remembered));
        Assert.Equal(SideId.Orange, remembered.Side);
        Assert.Equal(TestMatches.Station, remembered.Definition);
        Assert.Equal(stood, remembered.Position);

        // The memory survives a keyframe.
        Match restored = TestMatches.OnFlatGround(fogOfWar: true, format: MatchFormat.FreeForAllThree);
        restored.RestoreKeyframe(match.CaptureKeyframe());
        Assert.True(restored.Fog.TeamOf(SideId.Cyan).TryGetRememberedBuilding(station, out _));

        TestOrders.WalkTo(match, worker, _west);
        match.Fog.Refresh();
        Assert.DoesNotContain(station, cyan.DiscoveredBuildings);
        Assert.False(cyan.TryGetRememberedBuilding(station, out _));
    }

    [Fact]
    public void ATimedRevealShowsAnEnemyUntilItRunsOut()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _west);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _east);

        match.Fog.Reveal(SideId.Cyan, enemy, 1f);
        Assert.True(match.Fog.IsVisibleTo(SideId.Cyan, enemy));
        Assert.True(match.Fog.CanTarget(SideId.Cyan, enemy));

        match.Fog.Tick(0.6f);
        Assert.True(match.Fog.IsVisibleTo(SideId.Cyan, enemy));
        match.Fog.Tick(0.6f);
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, enemy));
        Assert.Empty(match.Fog.TeamOf(SideId.Cyan).Reveals);
    }

    [Fact]
    public void OnlySidesThatKnowTheEnemyHqsMayTargetThemUnseen()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true, sidesKnowingEnemyHqs: [SideId.Orange]);
        EntityId cyanHq = match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-12f, 0f, -12f));
        EntityId orangeHq = match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(12f, 0f, 12f));

        Assert.True(match.Fog.CanTarget(SideId.Orange, cyanHq));
        Assert.True(match.Fog.TeamOf(SideId.Orange).HasDiscoveredBuilding(cyanHq));
        Assert.False(match.Fog.CanTarget(SideId.Cyan, orangeHq));
        Assert.False(match.Fog.TeamOf(SideId.Cyan).HasDiscoveredBuilding(orangeHq));
    }

    [Fact]
    public void WithoutFogOfWarEverythingIsSeen()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _east);

        Assert.True(match.Fog.IsVisibleTo(SideId.Cyan, enemy));
        Assert.True(match.Fog.IsVisible(SideId.Cyan, _east));
    }

    [Fact]
    public void TheFogIsInTheStateHash()
    {
        Match explored = TestMatches.OnFlatGround(fogOfWar: true);
        Match unexplored = TestMatches.OnFlatGround(fogOfWar: true);
        Assert.Equal(explored.ComputeStateHash(), unexplored.ComputeStateHash());

        explored.Fog.ExploreAll(SideId.Cyan);

        Assert.NotEqual(explored.ComputeStateHash(), unexplored.ComputeStateHash());
    }

    [Fact]
    public void RestoringAKeyframeGivesTheSameFogAsPlayingOn()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _west);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _east);
        match.AddDeposit(ShippedGoods.Wood, new Vector3(0f, 0f, 3f), 40);
        TestMatches.RunTicks(match, 2);
        match.Fog.Reveal(SideId.Cyan, enemy, 3f);
        match.Submit(SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [worker], _east, -1f, TestOrders.StoppingDistance));

        SimulationKeyframe keyframe = match.CaptureKeyframe();
        TestMatches.RunTicks(match, 90);
        ulong uninterrupted = match.ComputeStateHash();
        TeamFog cyan = match.Fog.TeamOf(SideId.Cyan);
        VisibilityState[] cells = [.. cyan.Cells];

        match.RestoreKeyframe(keyframe);
        Assert.Equal(keyframe.StateHash, match.ComputeStateHash());
        TestMatches.RunTicks(match, 90);

        Assert.Equal(uninterrupted, match.ComputeStateHash());
        Assert.Equal(cells, cyan.Cells);
    }

    [Fact]
    public void WhileNothingMovesATeamSeesTheSameAsWhenEverySourceIsAsked()
    {
        Match match = LargeLongMatch.Declare(MatchFormat.FreeForAllFour, StageScenarios.DefaultSeed, new LargeLongMatchSize()).Build().Match;
        TestMatches.RunTicks(match, 2);
        EntityId[] targets = [.. match.Units.Select(unit => unit.Id), .. match.Buildings.Select(building => building.Id)];

        List<bool> asked = [];
        List<bool> looked = [];
        foreach (SideId side in match.Units.Select(unit => unit.Side).Distinct())
        {
            asked.AddRange(SeenBy(side));
            using FogOfWar.StillScope still = match.Fog.WhileNothingMoves();
            looked.AddRange(SeenBy(side));
        }

        Assert.Contains(true, asked);
        Assert.Contains(false, asked);
        Assert.Equal(asked, looked);

        // Places up to a little beyond the Map, too, whose tiles are those at its edge.
        IEnumerable<bool> SeenBy(SideId side) =>
        [
            .. targets.Select(id => match.Fog.IsVisibleTo(side, id)),
            .. match.Deposits.Select(deposit => match.Fog.IsDepositVisible(side, deposit.Id)),
            .. from x in Enumerable.Range(-26, 53) from z in Enumerable.Range(-26, 53) select match.Fog.IsVisible(side, new Vector3(x * 5f, 0f, z * 5f)),
        ];
    }

    [Fact]
    public void WhileNothingMovesATeamSeesFromWhereItsSourcesAreByThen()
    {
        // Large enough that who sees one place is nowhere near the other.
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { FogOfWar = true, MapSize = new Vector2(128f, 128f) };
        Match match = new(settings, TestMatches.Definitions(), TestMaps.FlatPathfinder(128, 128));
        Vector3 west = new(-50f, 0f, 0f);
        Vector3 east = new(50f, 0f, 0f);
        EntityId scout = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, west);
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, east);
        Assert.Equal([(true, false), (false, true)], Seen());

        TestOrders.WalkTo(match, scout, west + new Vector3(0f, 0f, 40f), maxSeconds: 60f);
        Assert.Equal([(false, false), (false, true)], Seen());

        match.ChangeOwner(match.GetBuilding(station), SideId.Cyan);
        Assert.Equal([(false, true), (false, false)], Seen());

        TestHeroes.Kill(match, station);
        match.AddBuilding(SideId.Orange, TestMatches.Station, west);
        Assert.Equal([(false, false), (true, false)], Seen());

        // What Cyan and then Orange see of the west and of the east, all without anything moving between.
        (bool West, bool East)[] Seen()
        {
            using FogOfWar.StillScope still = match.Fog.WhileNothingMoves();
            return [.. new[] { SideId.Cyan, SideId.Orange }.Select(side => (match.Fog.IsVisible(side, west), match.Fog.IsVisible(side, east)))];
        }
    }

    /// <summary>A 1v1 match on 32 m of ground whose east half (x ≥ 0) is one Level up.</summary>
    private static Match OnStep()
    {
        var terrain = MapTerrain.CreateFlat(32, 32);
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 16; x < terrain.CellsX; x++)
            {
                terrain.SetLevel(terrain.Index(x, z), 1);
            }
        }

        GeneratedMap map = new(TestMapSettings.Default, 1, 0, terrain, new Vector3(-12f, 0f, -12f), new Vector3(12f, MapTerrain.LevelHeight, 12f), []);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 1) { Map = map };
        return new Match(settings, TestMatches.Definitions(), TestMaps.Pathfinder(terrain));
    }
}
