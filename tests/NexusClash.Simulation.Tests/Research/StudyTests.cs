using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestResearch;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>A building where people study: what they learn, what comes next, and what is lost with it.</summary>
public sealed class StudyTests
{
    /// <summary>The hall wants the Goods brought for it, and says so once only they are missing.</summary>
    [Fact]
    public void ACrewTurnsTimeAndGoodsIntoATechnologyThatOpensABuilding()
    {
        Match match = Begin([Technology(First, Granary) with { Goods = [new(TestColonies.Planks, 2)] }]);
        EntityId hall = CrewedHall(match);
        Assert.Equal(OrderRejection.NeedsTechnology, Place(match, Granary));

        Assert.Equal(OrderRejection.None, Study(match, hall, First));
        Run(match, 5);
        Assert.InRange(StudyOf(match, First)!.Knowledge, 4f, 6f);
        Run(match, 10);
        Assert.Equal((Knowledge, false), ((int)StudyOf(match, First)!.Knowledge, Knows(match, First)));
        Assert.Equal((ReasonKind.LacksGood, TestColonies.Planks), (WhyStopped(match, hall)!.Steps[0].Kind, WhyStopped(match, hall)!.Steps[0].Good));

        TestColonies.Carry(match, [TestColonies.WorkersOf(match)[0]], hall, good: TestColonies.Planks);
        Assert.True(TestMatches.RunUntil(match, () => Knows(match, First), 40f));
        Assert.Equal(0, TestColonies.In(match, hall, StoreRole.InTray)[TestColonies.Planks]);
        Assert.Equal(OrderRejection.None, Place(match, Granary));
        Assert.Null(WhyStopped(match, hall)); // There is nothing left to learn.
    }

    /// <summary>An empty hall learns nothing, and one without a technology says that it waits for its player.</summary>
    [Fact]
    public void WithoutACrewOrATechnologyNothingIsLearned()
    {
        Match match = Begin(Three());
        EntityId hall = match.AddBuilding(SideId.Cyan, Hall, new Vector3(-4f, 0f, 0f));
        Assert.Equal(ReasonKind.NothingToStudy, WhyStopped(match, hall)!.Cause.Kind);

        Study(match, hall, First);
        Run(match, 5);

        Assert.Equal(0f, StudyOf(match, First)!.Knowledge);
        Assert.Equal(ReasonKind.NoCrew, WhyStopped(match, hall)!.Steps[0].Kind);
    }

    [Fact]
    public void ChangingTheTechnologyKeepsWhatIsKnownOfTheOldOneWhichComesNext()
    {
        Match match = Begin(Three());
        EntityId hall = CrewedHall(match);
        Queue(match, Second); // Nobody studies anything, so it begins at once.
        Run(match, 6);
        float before = StudyOf(match, Second)!.Knowledge;

        Assert.Equal(OrderRejection.None, Study(match, hall, First));
        Assert.Equal((before, false), (StudyOf(match, Second)!.Knowledge, StudyOf(match, Second)!.IsOpen));
        Assert.Equal([Second], QueueOf(match));

        Assert.True(TestMatches.RunUntil(match, () => Knows(match, First), Knowledge + 2f));
        Assert.True(StudyOf(match, Second)!.IsOpen);
        Run(match, Knowledge - (int)before + 1);
        Assert.True(Knows(match, Second));
    }

    /// <summary>Two halls share one queue. What was begun in the one that burns is lost and comes first again; what the Side knows stays.</summary>
    [Fact]
    public void ADestroyedHallTakesWhatWasBegunThereAndNothingElse()
    {
        Match match = Begin(Three());
        match.StageTechnologies(SideId.Cyan, First);
        EntityId burning = CrewedHall(match);
        EntityId other = CrewedHall(match, z: 10f);
        Study(match, burning, Second);
        Study(match, other, Third);
        Run(match, 5);

        List<TickEvent> events = [];
        match.Submit(SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, burning));
        TestMatches.RunUntil(match, () => false, 0.2f, events);

        Assert.Equal(1, events.OfType<StudiesLost>().Single().Count);
        Assert.Null(StudyOf(match, Second));
        Assert.Equal([Second], QueueOf(match));
        Assert.True(StudyOf(match, Third)!.Knowledge > 0f);
        Assert.True(Knows(match, First));
    }

    [Fact]
    public void AHallTakenDownLeavesWhatWasBegunToTheNext()
    {
        Match match = Begin(Three());
        EntityId old = CrewedHall(match);
        Study(match, old, First);
        Run(match, 5);
        EntityId other = CrewedHall(match, z: 10f);

        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.ForBuilding(MatchOrderKind.Deconstruct, SideId.Cyan, old)));
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(old, out _), 60f));
        Run(match, 1);

        Assert.Equal((other, true), (StudyOf(match, First)!.Building, StudyOf(match, First)!.IsOpen));
        Assert.True(StudyOf(match, First)!.Knowledge >= 5f);
    }

    /// <summary>A technology may wait in the queue behind what it needs, and leaves it with that.</summary>
    [Fact]
    public void TheQueueHoldsOnlyWhatCanBeLearnedInTheEnd()
    {
        Match match = Begin([.. Three(), Technology(new("late"), TestColonies.Depot) with { Tier = LongTiers.Settlement }]);

        Assert.Equal(OrderRejection.NeedsOtherTechnology, Queue(match, Third));
        Assert.Equal(OrderRejection.NeedsTier, Queue(match, new("late")));
        Assert.Equal(OrderRejection.UnknownTechnology, Queue(match, new("nonsense")));
        Assert.Equal([OrderRejection.None, OrderRejection.None, OrderRejection.None], [Queue(match, First), Queue(match, Third), Queue(match, Second)]);
        Assert.Equal(OrderRejection.QueueUnchanged, Queue(match, First));
        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.MoveStudy(SideId.Cyan, Second, 0)));
        Assert.Equal([Second, First, Third], QueueOf(match));

        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.UnqueueStudy(SideId.Cyan, First)));
        Assert.Equal([Second], QueueOf(match));

        match.StageTechnologies(SideId.Cyan, First);
        EntityId hall = match.AddBuilding(SideId.Cyan, Hall, new Vector3(-4f, 0f, 0f));
        Assert.Equal(OrderRejection.TechnologyKnown, Study(match, hall, First));
        Assert.Equal(OrderRejection.None, Study(match, hall, Third));
        Assert.Equal(OrderRejection.NotAStudyBuilding, Study(match, TestColonies.HqOf(match), Second));
        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.StopStudy(SideId.Cyan, hall)));
        Assert.Equal(Second, match.RightsOf(SideId.Cyan).Research![NotesOf(match).Studies.Single(study => study.IsOpen).Technology].Id); // The next of the queue.
    }

    /// <summary>Second Seam as it ships: whoever stood idle by the empty Deposit goes on at once.</summary>
    [Fact]
    public void ATechnologyChangesANumberTheRulesUse()
    {
        Match match = Begin([new() { Id = First, Knowledge = Knowledge, Effects = [new DigEmptyDeposits(500)] }]);
        EntityId station = match.AddBuilding(SideId.Cyan, new DefinitionId("stone_station"), new Vector3(0f, 0f, 14f));
        match.AddDeposit(TestColonies.Stone, new Vector3(6f, 0f, 14f), 4);
        EntityId worker = TestColonies.WorkerBeside(match, station, new Vector3(4f, 0f, 0f));
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        Run(match, 30);
        Assert.Equal(4, TestColonies.In(match, station, StoreRole.OutTray)[TestColonies.Stone]);

        match.StageTechnologies(SideId.Cyan, First);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, station, StoreRole.OutTray)[TestColonies.Stone] > 4, 90f));
    }

    /// <summary>Robots are nobody's crew: machines study in their hall, and only with power.</summary>
    [Fact]
    public void AFactionWithoutACrewForItStudiesOnPower()
    {
        Match match = TestColonies.BeginWith(whole => With(whole, Three()), TestFactions.Clankers);
        EntityId hall = match.AddBuilding(SideId.Cyan, Hall, new Vector3(-4f, 0f, 0f));
        Study(match, hall, Third);
        Run(match, 3);

        Assert.Equal(0f, StudyOf(match, Third)!.Knowledge);
        Assert.Equal(ReasonKind.NoPower, WhyStopped(match, hall)!.Steps[0].Kind);
    }

    private static Standstill? WhyStopped(Match match, EntityId building) => match.WhyStopped(match.GetBuilding(building));
}
