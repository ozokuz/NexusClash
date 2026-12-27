using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Peoples;

/// <summary>Winning by Renown: enough of it, and more than every rival, for one whole Weather cycle.</summary>
public sealed class RenownVictoryTests
{
    private static readonly MapEventsRecord _plain = TestPeoples.Events(TestPeoples.Plain);
    private static readonly MapEventsRecord _events = _plain with { Peoples = _plain.Peoples! with { Victory = new RenownVictoryRecord(3, 1) } };

    [Fact]
    public void WhoeverKeepsEnoughAndTheLeadForAWholeCycleWins()
    {
        (Match match, EntityId people) = Settle();
        match.StageLiking(people, SideId.Cyan, 3);
        TestLongEvents.Run(match, 0.2f);
        Assert.Equal([2, 0], WinsIn(match));

        // The rest of the cycle in which it began doesn't count.
        TestPeoples.EndCycle(match);
        Assert.Equal((false, 1), (match.Outcome.IsOver, WinsIn(match)[0]));
        TestKeyframes.AssertPlaysOn(match, () => TestLongEvents.Begin(_events), TestPeoples.EndCycle);
        Assert.Equal((new TeamId(0), MatchEndReason.Renown), (match.Outcome.WinningTeam, match.Outcome.EndReason));
        Assert.Equal([SideId.Orange], match.Outcome.DefeatGroups.Single());
    }

    [Fact]
    public void LosingTheFlagForAMomentStartsItAllAgain()
    {
        (Match match, EntityId people) = Settle();
        match.StageLiking(people, SideId.Cyan, 3);
        TestPeoples.EndCycle(match);
        match.StageLiking(people, SideId.Orange, 4);
        TestLongEvents.Run(match, 0.2f);
        Assert.Equal([0, 2], WinsIn(match));
        match.StageLiking(people, SideId.Cyan, 5);
        TestPeoples.EndCycle(match);
        Assert.False(match.Outcome.IsOver);
    }

    private static (Match Match, EntityId People) Settle()
    {
        Match match = TestLongEvents.Begin(_events);
        return (match, match.StagePeople(TestPeoples.Plain.Id, TestPeoples.Home));
    }

    private static ValueList<int> WinsIn(Match match) => TestDeals.Seen(match, SideId.Orange).Events!.Open!.WinsIn;
}
