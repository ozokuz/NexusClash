using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;
using NexusClash.Simulation.Peoples.Wishes;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Peoples;

/// <summary>The kind of people that wants every crossing lit: lamps that burn what it is brought, work in their light in a Storm, and a grudge when they go dark.</summary>
public sealed class LongWicksTests
{
    private const float Reach = 5f;
    private static readonly DefinitionId _planks = TestLongEvents.Planks;
    private static readonly NeutralPeopleRecord _wicks = TestPeoples.Plain with
    {
        Id = new("wick_folk"),
        Wishes = [new LightCrossings(TestPeoples.Lamp, Reach), new BringGoods([_planks], 3, 3)],
        Gifts = [new WorkInLight(SeesFrom: 1)],
    };

    [Fact]
    public void LampsAtEveryCrossingAreLikedAndGoingDarkIsAGrudge()
    {
        (Match match, EntityId people) = TestPeoples.Settle(_wicks);
        Cross(match, -20);
        Cross(match, 24);
        TestPeoples.EndCycle(match);
        Assert.Equal((0, 0), Cyan(match));
        Assert.Equal(new WishProgress(0, 1, false), TestPeoples.Liking(match, SideId.Cyan, SideId.Cyan).Wishes[0]);

        match.AddBuilding(SideId.Cyan, TestPeoples.Lamp, new Vector3(-18.5f, 0f, -8.5f));
        TestPeoples.Bring(match, SideId.Cyan, people, _planks, 3);
        Assert.Equal(new WishProgress(1, 1, true), TestPeoples.Liking(match, SideId.Cyan, SideId.Cyan).Wishes[0]);
        TestPeoples.EndCycle(match);
        Assert.Equal((1, 0), Cyan(match));

        // They still burn through this cycle. Nobody brings anything, so then they don't.
        TestPeoples.EndCycle(match);
        Assert.Equal((0, 3), Cyan(match));
        Assert.Equal(LikingReason.Insult, TestPeoples.Liking(match, SideId.Cyan).Notes[^1].Reason);
    }

    [Fact]
    public void NoStormHarmsWhoeverStandsInTheLightAndWhoTheyLikeSeesThem()
    {
        (Match match, EntityId people) = TestPeoples.Settle(true, _wicks);
        var place = new Vector3(-18f, 0f, -10f);
        EntityId lit = TestLongEvents.Units(match, SideId.Cyan, 1, place)[0];
        EntityId dark = TestLongEvents.Units(match, SideId.Cyan, 1, place + new Vector3(0f, 0f, -14f))[0];
        match.AddBuilding(SideId.Cyan, TestPeoples.Lamp, place + new Vector3(2f, 0f, 0f));
        TestPeoples.Bring(match, SideId.Cyan, people, _planks, 3);
        match.StageLiking(people, SideId.Cyan, 3);
        TestLongEvents.Run(match, 0.5f);
        Assert.False(match.Fog.IsVisibleTo(SideId.Orange, lit));

        match.StageLiking(people, SideId.Orange, 1);
        TestLongEvents.Run(match, 0.5f);
        Assert.True(match.Fog.IsVisibleTo(SideId.Orange, lit));
        Assert.False(match.Fog.IsVisibleTo(SideId.Orange, dark));

        match.StageWeather(WeatherPhase.Storm, 20f, match.Weather!.Number);
        TestKeyframes.AssertPlaysOn(match, () => TestPeoples.Begin(true, _wicks), each => TestLongEvents.Run(each, 8f));
        Assert.Equal(match.GetUnit(lit).MaxHp, match.GetUnit(lit).Hp);
        Assert.True(match.GetUnit(dark).Hp < match.GetUnit(dark).MaxHp);

        // While nobody comes it is a lamp like any other.
        int whole = match.GetUnit(lit).Hp;
        ((IEventHost)match).KeepAway(1);
        TestLongEvents.Run(match, 8f);
        Assert.True(match.GetUnit(lit).Hp < whole);
        Assert.False(match.Fog.IsVisibleTo(SideId.Orange, lit));
    }

    /// <summary>The lamp is there for them alone: where they don't live nobody can place one.</summary>
    [Fact]
    public void NobodyPlacesALampWhereTheyDontLive()
    {
        Match match = TestPeoples.Begin(false, _wicks);
        Assert.Equal(LockReason.NeedsPeople, match.MayMake(SideId.Cyan, TestPeoples.Lamp, isBuilding: true).Lock);
        match.StagePeople(_wicks.Id, TestPeoples.Home);
        Assert.NotEqual(LockReason.NeedsPeople, match.MayMake(SideId.Cyan, TestPeoples.Lamp, isBuilding: true).Lock);
    }

    private static (int Liking, int GrudgeCycles) Cyan(Match match) => (TestPeoples.Liking(match, SideId.Cyan).Liking, TestPeoples.Liking(match, SideId.Cyan).GrudgeCycles);

    /// <summary>Two roads that cross ten metres north of the line between the HQs.</summary>
    private static void Cross(Match match, int x)
    {
        (int X, int Z) middle = TestRoads.CellOf(match, new Vector3(x + 0.5f, 0f, -9.5f));
        match.StageRoad(RoadKind.Dirt, (middle.X - 3, middle.Z), (middle.X + 3, middle.Z));
        match.StageRoad(RoadKind.Dirt, (middle.X, middle.Z - 3), (middle.X, middle.Z + 3));
    }
}
