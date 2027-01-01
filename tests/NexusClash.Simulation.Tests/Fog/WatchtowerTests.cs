using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Fog;

/// <summary>What somebody in a Watchtower sees, warns of and lights.</summary>
public sealed class WatchtowerTests
{
    private static readonly Vector3 _place = new(-10f, 0f, 10f);

    /// <summary>The Guest's own fog has to say the same, from nothing but what it is sent.</summary>
    [Fact]
    public void ItSeesFarOnlyWithSomebodyInIt()
    {
        Match match = TestColonies.Begin(fogOfWar: true);
        EntityId tower = match.AddBuilding(SideId.Cyan, TestWatches.Watchtower, _place);
        EntityId enemy = TestWatches.Enemy(match, _place + new Vector3(28f, 0f, 0f));
        ViewFog guest = ViewFogTests.ForGuest(match, SideId.Cyan);
        TestMatches.RunTicks(match, 1);
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, enemy));

        TestWatches.Man(match, tower);
        TestMatches.RunTicks(match, 1);

        Assert.True(match.Fog.IsVisibleTo(SideId.Cyan, enemy));
        ViewFogTests.AssertSameFog(match, guest, SideId.Cyan);
    }

    [Fact]
    public void ItSeesOntoHighGroundOneLevelUp()
    {
        GeneratedMap map = TestElevationMaps.TwoLevelMap();
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 1)
        {
            Map = map,
            Mode = TestColonies.Mode,
            Environment = TestColonies.ForestWorld,
            Factions = [ShippedElarans.Id, ShippedElarans.Id],
            FogOfWar = true,
        };
        Match match = new(settings, OpenCountry.Definitions.ReachableBy([ShippedElarans.Id], [], TestColonies.Mode, OpenCountry.Definitions.Environments.Single(world => world.Id == TestColonies.ForestWorld)), TestMaps.Pathfinder(map.Terrain));
        Vector3 low = map.Terrain.OnGround(new Vector3(-6f, 0f, 12f));
        Vector3 high = map.Terrain.OnGround(new Vector3(4f, 0f, 12f));
        Assert.True(high.Y > low.Y);
        EntityId tower = match.AddBuilding(SideId.Cyan, TestWatches.Watchtower, low);
        EntityId enemy = TestWatches.Enemy(match, high);
        ViewFog guest = ViewFogTests.ForGuest(match, SideId.Cyan);
        TestMatches.RunTicks(match, 1);
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, enemy));

        TestWatches.Man(match, tower);
        TestMatches.RunTicks(match, 1);

        Assert.True(match.Fog.IsVisibleTo(SideId.Cyan, enemy));
        Assert.Equal(VisibilityState.Visible, match.Fog.CellAt(SideId.Cyan, high));
        ViewFogTests.AssertSameFog(match, guest, SideId.Cyan);
    }

    /// <summary>One warning for all that come at once, none for a Worker or for whoever stays in sight, and one more for those that come later.</summary>
    [Fact]
    public void ItWarnsItsOwnTeamOfEachAttackOnce()
    {
        Match match = TestColonies.Begin(fogOfWar: true);
        TestWatches.Man(match, match.AddBuilding(SideId.Cyan, TestWatches.Watchtower, _place));
        Vector3 inSight = _place + new Vector3(25f, 0f, 0f);
        match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), inSight + new Vector3(0f, 0f, 4f));
        Assert.Equal((0, 0), Warnings(match, 2f));

        TestWatches.Enemy(match, inSight);
        TestWatches.Enemy(match, inSight + new Vector3(0f, 0f, 2f));
        Assert.Equal((1, 0), Warnings(match, 30f));

        TestWatches.Enemy(match, inSight + new Vector3(0f, 0f, -2f));
        Assert.Equal((1, 0), Warnings(match, 30f));
    }

    /// <summary>A Hazard that hides the land shortens the sight, unless the lamp is lit; then the tower is no secret.</summary>
    [Fact]
    public void ALitLampSeesThroughAHazardAndShowsTheTower()
    {
        Match match = TestColonies.Begin(fogOfWar: true, changes: "environments.forest_world.Storm.Hazards.rain.WatchPercent=30");
        EntityId tower = match.AddBuilding(SideId.Cyan, TestWatches.Watchtower, _place);
        TestWatches.Man(match, tower);
        EntityId enemy = TestWatches.Enemy(match, _place + new Vector3(25f, 0f, 0f));
        match.StageWeather(WeatherPhase.Storm, secondsLeft: 60f);
        TestMatches.RunTicks(match, 1);
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, enemy));
        Assert.False(Observer.Observe(match, Viewer.Of(SideId.Orange)).Sees(tower));

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.LightLamp(SideId.Cyan, tower, lit: true)).Succeeded);
        TestMatches.RunTicks(match, 1);

        Assert.True(match.Fog.IsVisibleTo(SideId.Cyan, enemy));
        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Orange)).Sees(tower));
    }

    private static (int Own, int Rivals) Warnings(Match match, float seconds)
    {
        (int own, int rivals) = (0, 0);
        for (int tick = 0; tick < seconds * TickRate.TicksPerSecond; tick++)
        {
            IReadOnlyList<TickEvent> events = match.Step().Events;
            own += Heard(events, SideId.Cyan);
            rivals += Heard(events, SideId.Orange);
        }

        return (own, rivals);

        int Heard(IReadOnlyList<TickEvent> events, SideId side) => Observer.FilterEvents(events, null, match, Viewer.Of(side)).OfType<EnemySighted>().Count();
    }
}
