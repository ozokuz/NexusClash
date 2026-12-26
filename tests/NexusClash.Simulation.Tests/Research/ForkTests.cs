using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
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

    /// <summary>A queue decides nothing until its turn comes, but holds only one of the two; to begin with the other takes this one out, with what comes after it.</summary>
    [Fact]
    public void TheQueueHoldsOneWayAndGivesItUpForTheOther()
    {
        Match match = Begin(Fork());
        Assert.Equal([OrderRejection.None, OrderRejection.None], [Queue(match, Second), Queue(match, Third)]);
        Assert.Equal(OrderRejection.OtherWayQueued, Queue(match, First));
        Assert.True(NotesOf(match).OutOfReach.IsEmpty);

        EntityId hall = match.AddBuilding(SideId.Cyan, Hall, new System.Numerics.Vector3(-4f, 0f, 0f));
        Assert.Equal(OrderRejection.None, Study(match, hall, First));
        Assert.Empty(QueueOf(match));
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
