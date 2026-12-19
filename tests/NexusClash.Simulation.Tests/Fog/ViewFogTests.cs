using System.Numerics;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Fog;

/// <summary>
/// A LAN Guest's fog: worked out from nothing but the <see cref="MatchView"/>s it receives, with
/// the same sight as the match, so it matches the Host's Team fog without learning more.
/// </summary>
public sealed class ViewFogTests
{
    private static readonly Vector3 _west = new(-10f, 0f, 0f);
    private static readonly Vector3 _east = new(10f, 0f, 0f);

    [Fact]
    public void TheFogWorkedOutFromEachViewMatchesTheHostsTeamFog()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId deposit = match.AddDeposit(RawResourceType.Wood, _west + new Vector3(3f, 0f, 2f), 50);
        match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-12f, 0f, -12f));
        EntityId enemyStation = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(2f, 0f, 0f));
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west);
        match.SpawnRobot(SideId.Orange, TestMatches.Worker, _east + new Vector3(2f, 0f, 8f));
        ViewFog guest = ForGuest(match, SideId.Cyan);

        match.Submit(SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [worker], _east, -1f, TestOrders.StoppingDistance));
        for (int tick = 0; tick < 150; tick++)
        {
            TestMatches.RunTicks(match, 1);
            AssertSameFog(match, guest, SideId.Cyan);
        }

        TeamFog fog = guest.Update(Unfogged(Observer.Observe(match, Viewer.Of(SideId.Cyan))));
        Assert.True(fog.HasDiscoveredDeposit(deposit));
        Assert.True(fog.HasDiscoveredBuilding(enemyStation));
    }

    [Fact]
    public void AnEnemysSightNeverShowsInTheGuestsFog()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west);
        match.SpawnRobot(SideId.Orange, TestMatches.Worker, _east);
        match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(10f, 0f, 10f));
        ViewFog guest = ForGuest(match, SideId.Cyan);

        TestMatches.RunTicks(match, 1);
        TeamFog fog = guest.Update(Unfogged(Observer.Observe(match, Viewer.Of(SideId.Cyan))));

        Assert.Equal(VisibilityState.Unexplored, CellAt(guest, fog, _east));
        Assert.Equal(VisibilityState.Unexplored, CellAt(guest, fog, new Vector3(10f, 0f, 10f)));
        Assert.Equal(VisibilityState.Visible, CellAt(guest, fog, _west));
    }

    [Fact]
    public void ACliffBlocksTheGuestsSightUphillAsItBlocksTheHosts()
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
        Match match = new(new MatchStartSettings(MatchFormat.OneVsOne, 1) { Map = map, FogOfWar = true }, TestMatches.Definitions(), new DotRecastPathfinder(terrain));
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-3f, 0f, 0f));
        match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(3f, MapTerrain.LevelHeight, 0f));
        ViewFog guest = ForGuest(match, SideId.Cyan);

        TestMatches.RunTicks(match, 1);

        AssertSameFog(match, guest, SideId.Cyan);
    }

    private static ViewFog ForGuest(Match match, SideId side) =>
        new(match.Settings.Format, side, match.Map?.Size ?? match.Settings.MapSize, match.Map?.Terrain, match.Definitions);

    /// <summary>The view as the wire carries it: without the Host's fog.</summary>
    private static MatchView Unfogged(MatchView view) => view with { Fog = null };

    private static VisibilityState CellAt(ViewFog guest, TeamFog fog, Vector3 position)
    {
        Assert.True(guest.TryGetCell(position, out int x, out int z));
        return fog.Cells[guest.CellIndex(x, z)];
    }

    private static void AssertSameFog(Match match, ViewFog guest, SideId side)
    {
        MatchView view = Observer.Observe(match, Viewer.Of(side));
        TeamFog fog = guest.Update(Unfogged(view));
        TeamFog host = view.Fog!;
        Assert.Equal(match.Fog.Width, guest.Width);
        Assert.Equal(match.Fog.Height, guest.Height);
        Assert.Equal(match.Fog.Origin, guest.Origin);
        Assert.Equal(host.Cells, fog.Cells);
        Assert.Equal(host.DiscoveredDeposits, fog.DiscoveredDeposits);
        Assert.Equal(host.DiscoveredBuildings, fog.DiscoveredBuildings);
    }
}
