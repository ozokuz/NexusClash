using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Singing Seam: it is safe up to a number, and nobody hears where that ends.</summary>
public sealed class SingingSeamTests
{
    private static readonly DefinitionId _crystal = new("crystal");
    private static readonly CutSeam _seam = new(_crystal, Pieces: 12, CutSeconds: 2, Heap: 5, BreaksFrom: 8, BreaksTo: 11, QuietSeconds: 10, Yield: 500);

    [Fact]
    public void ItBreaksSomewhereBetweenAndEveryPieceCutLiesThere()
    {
        Match match = Open(out EntityId[] _);
        int cuts = 0;
        while (match.CurrentEvent?.Contest != null)
        {
            cuts = Seen(match).Parts[0].Count;
            TestLongEvents.Run(match, 0.1f);
        }

        Assert.InRange(cuts + 1, 8, 11);
        Assert.InRange(TestLongEvents.OnGround(match)[_crystal], 8, 11);
        Assert.DoesNotContain(match.Deposits, deposit => deposit.Good == _crystal);
    }

    [Fact]
    public void LeftAloneInTimeItSettlesIntoARichDeposit()
    {
        Match match = Open(out EntityId[] cutters);
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Parts[0].Count >= 3, 20f), "Nobody cut.");
        TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, cutters, new Vector3(-20f, 0f, 0f), 1f, 0.5f));
        Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent?.Contest == null, 20f), "It still hums.");
        Assert.Equal(500, match.Deposits.Single(deposit => deposit.Good == _crystal).RemainingYield);
    }

    private static Match Open(out EntityId[] cutters)
    {
        Match match = TestLongEvents.Open(TestLongEvents.Of(_seam, 100));
        TestLongEvents.Run(match, 0.1f);
        cutters = TestLongEvents.Units(match, SideId.Cyan, 2, new Vector3(1f, 0f, 0f));
        Assert.Equal(OrderRejection.None, TestLongEvents.Attend(match, SideId.Cyan, 0, cutters));
        return match;
    }

    private static FieldView Seen(Match match) => TestLongEvents.Seen<FieldView>(match, null);
}
