using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Fog;

/// <summary>
/// Every order outcome and placement answer can be worked out from the issuer's own MatchView: an
/// enemy building the Team remembers gets the same answer until the Team sees it gone, so probing
/// a remembered id every tick never tells when it died.
/// </summary>
public sealed class OrderFogLeakTests
{
    private static readonly Vector3 _lookout = new(-12f, 0f, 0f);
    private static readonly Vector3 _away = new(-12f, 0f, -12f);
    private static readonly Vector3 _stationSpot = new(-4f, 0f, 0f);
    private static readonly EntityId _unused = new(9_999);

    private static readonly MatchOrderKind[] _buildingOrders =
        [MatchOrderKind.Deconstruct, MatchOrderKind.PauseAutomaticFactory, MatchOrderKind.EnqueueRobot, MatchOrderKind.Demolish];

    private static readonly MatchOrderKind[] _workerOrders =
        [MatchOrderKind.AssignWorker, MatchOrderKind.DeliverCargo, MatchOrderKind.Build];

    [Fact]
    public void AnOrderOnARememberedEnemyBuildingIsAnsweredAlikeWhetherItStandsOrDiedOutOfSight()
    {
        Match match = RememberedStation(out EntityId scout, out EntityId station);

        OrderRejection[] standing = AnswersOn(match, scout, station);
        DemolishUnseen(match, station);
        OrderRejection[] diedUnseen = AnswersOn(match, scout, station);

        Assert.All(standing, rejection => Assert.Equal(OrderRejection.NotOwned, rejection));
        Assert.Equal(standing, diedUnseen);
    }

    [Fact]
    public void OnceTheTeamSeesARememberedBuildingGoneItIsAnsweredLikeAnIdNothingHas()
    {
        Match match = RememberedStation(out EntityId scout, out EntityId station);
        DemolishUnseen(match, station);

        match.PlaceRobot(scout, _lookout, 0f);
        TestMatches.RunTicks(match, 1);

        Assert.DoesNotContain(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Buildings, building => building.Id == station);
        Assert.Equal(AnswersOn(match, scout, _unused), AnswersOn(match, scout, station));
    }

    [Fact]
    public void PlacementBesideARememberedEnemyBuildingIsAnsweredAlikeWhetherItStandsOrDiedOutOfSight()
    {
        Match match = RememberedUphillStation(out EntityId station);
        // Low ground just west of the Cliff: the station stands uphill 0.1 m past the footprint's edge.
        Vector3 spot = new(-1.1f, 0f, 15f);

        PlacementRejection standing = match.CheckPlacement(SideId.Cyan, TestMatches.Turret, spot).Rejection;
        Assert.Equal(standing, Preview(match, spot));
        DemolishUnseen(match, station);

        Assert.Equal(PlacementRejection.BlockedByBuilding, standing);
        Assert.Equal(standing, match.CheckPlacement(SideId.Cyan, TestMatches.Turret, spot).Rejection);
        Assert.Equal(standing, Preview(match, spot));
    }

    [Fact]
    public void PlacementNeverAnswersFromABuildingTheTeamHasNotFound()
    {
        Match without = UphillMatch(out _);
        Match with = UphillMatch(out _);
        with.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(1.6f, MapTerrain.LevelHeight, 15f));
        TestMatches.RunTicks(with, 1);

        for (float x = -4f; x <= -0.5f; x += 0.25f)
        {
            for (float z = 12f; z <= 18f; z += 0.5f)
            {
                Vector3 spot = new(x, 0f, z);
                PlacementRejection blind = without.CheckPlacement(SideId.Cyan, TestMatches.Turret, spot).Rejection;
                Assert.Equal(blind, with.CheckPlacement(SideId.Cyan, TestMatches.Turret, spot).Rejection);
            }
        }
    }

    /// <summary>
    /// Cyan's Worker saw Orange's Station from <see cref="_lookout"/> and walked off to
    /// <see cref="_away"/>, so Cyan remembers the Station without seeing it.
    /// </summary>
    private static Match RememberedStation(out EntityId scout, out EntityId station)
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        scout = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _lookout);
        station = match.AddBuilding(SideId.Orange, TestMatches.Station, _stationSpot);
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(12f, 0f, 12f));
        TestMatches.RunTicks(match, 1);
        Assert.True(match.Fog.IsVisibleTo(SideId.Cyan, station));

        match.PlaceRobot(scout, _away, 0f);
        TestMatches.RunTicks(match, 1);
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, station));
        EntityId remembered = station;
        Assert.Contains(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Buildings, building => building.Id == remembered && building.IsRemembered);
        return match;
    }

    /// <summary>
    /// Cyan saw Orange's Station on the high ground beside the Cliff, then went down: its Worker on
    /// low ground sees the ground by the Cliff but not up it.
    /// </summary>
    private static Match RememberedUphillStation(out EntityId station)
    {
        Match match = UphillMatch(out EntityId scout);
        match.PlaceRobot(scout, new Vector3(5f, MapTerrain.LevelHeight, 15f), 0f);
        station = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(1.6f, MapTerrain.LevelHeight, 15f));
        TestMatches.RunTicks(match, 1);
        Assert.True(match.Fog.IsVisibleTo(SideId.Cyan, station));

        match.PlaceRobot(scout, new Vector3(-6f, 0f, 15f), 0f);
        TestMatches.RunTicks(match, 1);
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, station));
        return match;
    }

    /// <summary>The two-level Map with fog: a Cyan Worker on low ground west of the Cliff, Orange's HQ far off uphill, and Goods to build.</summary>
    private static Match UphillMatch(out EntityId scout)
    {
        GeneratedMap map = TestElevationMaps.TwoLevelMap();
        Match match = new(
            new MatchStartSettings(MatchFormat.OneVsOne, 1) { Map = map, FogOfWar = true },
            TestMatches.Definitions(),
            new DotRecastPathfinder(map.Terrain));
        scout = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-6f, 0f, 15f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(20f, MapTerrain.LevelHeight, -20f));
        TestMatches.SetGoods(match, SideId.Cyan, new GoodAmounts(500, 500, 500, 500, 500));
        TestMatches.RunTicks(match, 1);
        return match;
    }

    /// <summary>Orange demolishes <paramref name="station"/> while Cyan doesn't see it.</summary>
    private static void DemolishUnseen(Match match, EntityId station)
    {
        Assert.Equal(OrderRejection.None, OrderTestMatches.OnBuilding(match, MatchOrderKind.Demolish, SideId.Orange, station).Rejection);
        TestMatches.RunTicks(match, 2);
        Assert.False(match.TryGetBuilding(station, out BuildingState state) && state.IsAlive);
    }

    private static OrderRejection[] AnswersOn(Match match, EntityId worker, EntityId building)
    {
        List<OrderRejection> answers = new();
        foreach (MatchOrderKind kind in _buildingOrders)
        {
            answers.Add(OrderTestMatches.OnBuilding(match, kind, SideId.Cyan, building).Rejection);
        }

        foreach (MatchOrderKind kind in _workerOrders)
        {
            answers.Add(OrderTestMatches.Submit(match, kind, SideId.Cyan, [worker], building).Rejection);
        }

        return [.. answers];
    }

    private static PlacementRejection Preview(Match match, Vector3 at) =>
        PlacementPreview.Check(Observer.Observe(match, Viewer.Of(SideId.Cyan)), match.Definitions, match.Settings, SideId.Cyan, TestMatches.Turret, at).Rejection;
}
