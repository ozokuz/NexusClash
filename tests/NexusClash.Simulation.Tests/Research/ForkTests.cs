using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestResearch;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Two ways of which a Side goes one.</summary>
public sealed class ForkTests
{
    /// <summary>The first step decides: not the last, and not until it is lost again.</summary>
    [Fact]
    public void BeginningWithOneWayClosesTheOtherAndAllBehindItForGood()
    {
        Match match = Begin(Fork());
        EntityId hall = CrewedHall(match);
        Assert.Equal(OrderRejection.None, Study(match, hall, First));

        Assert.Equal(default(TechnologySet).With(NumberOf(match, Second)).With(NumberOf(match, Third)), NotesOf(match).OutOfReach);
        Assert.Equal(OrderRejection.OtherWayTaken, Study(match, hall, Second));
        Give(match, MatchOrder.DebugDestroy(SideId.Cyan, hall));
        Assert.Null(StudyOf(match, First));
        Assert.Equal([OrderRejection.OtherWayTaken, OrderRejection.OtherWayTaken], [Queue(match, Second), Queue(match, Third)]);
    }

    /// <summary>What somebody was told of both ways at a Map event decides nothing: the first step does, and then what it was told of the other is worth nothing.</summary>
    [Fact]
    public void WhoeverWasToldOfBothWaysStillGoesOnlyOne()
    {
        Match match = Begin(Fork());
        EntityId hall = CrewedHall(match);
        ((IEventHost)match).Teach(SideId.Cyan, First, 75);
        ((IEventHost)match).Teach(SideId.Cyan, Second, 75);
        Assert.True(NotesOf(match).OutOfReach.IsEmpty);

        Assert.Equal(OrderRejection.None, Study(match, hall, First));
        Assert.True(StudyOf(match, First)!.Knowledge >= Knowledge * 0.75f);
        Assert.Null(StudyOf(match, Second));
        Assert.Equal(OrderRejection.OtherWayTaken, Study(match, hall, Second));
    }

    /// <summary>A queue decides nothing until its turn comes, but holds only one of the two; to begin with the other takes this one out, with what comes after it.</summary>
    [Fact]
    public void TheQueueHoldsOneWayAndGivesItUpForTheOther()
    {
        Match match = Begin(Fork());
        Assert.Equal([OrderRejection.None, OrderRejection.None], [Queue(match, Second), Queue(match, Third)]);
        Assert.Equal(OrderRejection.OtherWayQueued, Queue(match, First));
        Assert.True(NotesOf(match).OutOfReach.IsEmpty);

        EntityId hall = match.AddBuilding(SideId.Cyan, Hall, new Vector3(-4f, 0f, 0f));
        Assert.Equal(OrderRejection.None, Study(match, hall, First));
        Assert.Empty(QueueOf(match));
    }

    /// <summary>The first real fork. The wheel drives for nothing until the wind is too strong; the boiler has to be fed, and burns on through the Storm.</summary>
    [Fact]
    public void WindAndWaterAndBoilerHousesMakeTwoColoniesThatDoNotPlayAlike()
    {
        DefinitionId wheel = new("great_wheel");
        DefinitionId boiler = new("boiler_house");
        Match match = TestColonies.Begin(tier: LongTiers.Settlement);
        Learn(SideId.Cyan, new("wind_and_water"), new("boiler_houses"));
        Learn(SideId.Orange, new("boiler_houses"), new("wind_and_water"));
        Assert.Equal([LockReason.None, LockReason.NeedsTechnology], [Open(SideId.Cyan, wheel), Open(SideId.Cyan, boiler)]);
        Assert.Equal([LockReason.NeedsTechnology, LockReason.None], [Open(SideId.Orange, wheel), Open(SideId.Orange, boiler)]);

        EntityId drivenByWind = DrivenBy(SideId.Cyan, wheel, -12f, out EntityId turning);
        EntityId drivenBySteam = DrivenBy(SideId.Orange, boiler, 12f, out EntityId burning);
        Run(match, 2);
        Assert.Equal((PowerState.Full, 0), (ShareOf(drivenByWind), ShareOf(drivenBySteam)));

        match.StageGoods(burning, StoreRole.InTray, [new GoodAmount(new("coal"), 6)]);
        match.StageWeather(WeatherPhase.Storm);
        Run(match, 15);
        Assert.Equal((true, PowerState.Full), (match.GetBuilding(turning).Hp < match.GetBuilding(turning).MaxHp, ShareOf(drivenBySteam)));
        Assert.Equal(match.GetBuilding(burning).MaxHp, match.GetBuilding(burning).Hp);

        void Learn(SideId side, DefinitionId way, DefinitionId other)
        {
            match.StageTechnologies(side, [new("swing_crews")]);
            EntityId hall = match.AddBuilding(side, Hall, new Vector3(-20f, 0f, side == SideId.Cyan ? 0f : 10f));
            Assert.Equal(OrderRejection.None, TestMatches.Order(match, side, MatchOrder.Study(side, hall, way)).Rejection);
            EntityId[] crew = [.. new[] { 0f, 1f }.Select(at => match.SpawnUnit(side, TestColonies.WorkerOf(match), match.GetBuilding(hall).Position + new Vector3(3.5f, 0f, at)))];
            TestMatches.Order(match, side, MatchOrder.ForUnits(MatchOrderKind.Crew, side, crew, hall));
            Run(match, 5);
            match.StageGoods(hall, StoreRole.InTray, [new GoodAmount(new("tools"), 4)]);
            match.StageKnowledge(hall, 1000f);
            Run(match, 2);
            Assert.True(match.RightsOf(side).Research!.NumberOf(way) is int number && OwnView(side).Research!.Notes!.Known.Contains(number));
            Assert.Equal(OrderRejection.OtherWayTaken, TestMatches.Order(match, side, MatchOrder.QueueStudy(side, other)).Rejection);
        }

        SideView OwnView(SideId side) => Observer.Observe(match, Viewer.Of(side)).SideOf(side)!;

        LockReason Open(SideId side, DefinitionId building) => match.RightsOf(side).Of(building, OwnView(side).Progress, isBuilding: true).Lock;

        EntityId DrivenBy(SideId side, DefinitionId drive, float z, out EntityId driver)
        {
            driver = match.AddBuilding(side, drive, new Vector3(0.5f, 0f, z));
            return match.AddBuilding(side, TestColonies.Sawmill, new Vector3(drive == boiler ? -6f : -3f, 0f, z));
        }

        int ShareOf(EntityId building) => match.GetBuilding(building).Power.Share;
    }

    /// <summary>The Swap names no fork of its own, and everybody hears of it as of the way it replaces.</summary>
    [Fact]
    public void ASwapStandsAtTheForkOfWhatItReplaces()
    {
        DefinitionId own = new("own");
        Match match = Begin(Fork(), [Technology(own, new("watchtower")) with { Place = FactionPlace.Swap, Swaps = First }]);
        Assert.True(match.RightsOf(SideId.Cyan).Research!.Announced.Contains(NumberOf(match, own)));

        Study(match, CrewedHall(match), own);
        Assert.Equal(OrderRejection.OtherWayTaken, Queue(match, Second));
    }
}
