using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Question Machine: it explains what another Side can do already, to whoever feeds it.</summary>
public sealed class QuestionMachineTests
{
    private static readonly FeedMachine _machine = new(new GoodAmount(TestLongEvents.Planks, 3), PerTrip: 5, AnswerSeconds: 5, new GoodAmount(TestColonies.Stone, 5), JamSeconds: 30, JamRenown: 1);

    [Fact]
    public void WhoeverFeedsItLearnsWhatAnotherSideCanDoAndTheOtherHearsNothingNew()
    {
        Match match = Open();
        DefinitionId idea = IdeaOf(match);
        Assert.Equal((LockReason.NeedsTier, LockReason.None), (match.MayMake(SideId.Cyan, idea).Lock, match.MayMake(SideId.Orange, idea).Lock));
        Assert.Equal(OrderRejection.EventHasEnough, Bring(match, SideId.Orange, TestLongEvents.Planks));
        Assert.Equal(OrderRejection.None, Bring(match, SideId.Cyan, TestLongEvents.Planks));
        Assert.True(TestMatches.RunUntil(match, () => match.MayMake(SideId.Cyan, idea).IsAllowed, 40f));
        Assert.Null(match.CurrentEvent?.Contest);

        // The Side's own game knows it as well, and nobody else's.
        MatchView own = MatchSnapshot.Decode(MatchSnapshot.Encode(Observer.Observe(match, Viewer.Of(SideId.Cyan)), [])).View;
        Assert.Contains(idea, own.SideOf(SideId.Cyan)!.Progress.Learned);
        Assert.Empty(Observer.Observe(match, Viewer.Of(SideId.Orange)).SideOf(SideId.Cyan)!.Progress.Learned);
    }

    [Fact]
    public void StoneInTheFunnelJamsItForAWhileAndCostsRenown()
    {
        Match match = Open();
        Assert.Equal(OrderRejection.None, Bring(match, SideId.Orange, TestColonies.Stone));
        Assert.True(TestMatches.RunUntil(match, () => match.RenownOf(SideId.Orange) == -1, 40f));
        Bring(match, SideId.Cyan, TestLongEvents.Planks);
        TestLongEvents.Run(match, 25f);
        Assert.False(match.MayMake(SideId.Cyan, IdeaOf(match)).IsAllowed);
        TestLongEvents.Run(match, 15f);
        Assert.Null(match.CurrentEvent?.Contest);
    }

    /// <summary>Orange is a Tier ahead.</summary>
    private static Match Open()
    {
        Match match = TestLongEvents.Begin(TestLongEvents.With(TestLongEvents.Of(_machine)));
        match.StageTier(SideId.Cyan, LongTiers.Outpost);
        match.StageTier(SideId.Orange, LongTiers.Settlement);
        TestLongEvents.Call(match);
        TestLongEvents.Run(match, 0.2f);
        TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-12f, 0f, 0f), new GoodAmount(TestLongEvents.Planks, 9), new GoodAmount(TestColonies.Stone, 9));
        TestLongEvents.Depot(match, SideId.Orange, new Vector3(22f, 0f, 0f), new GoodAmount(TestLongEvents.Planks, 9), new GoodAmount(TestColonies.Stone, 9));
        return match;
    }

    private static DefinitionId IdeaOf(Match match) => TestLongEvents.Seen<FieldView>(match, null).Parts[0].Good!.Value;

    private static OrderRejection Bring(Match match, SideId side, DefinitionId good) =>
        TestLongEvents.Deliver(match, side, good, TestLongEvents.Units(match, side, 1, new Vector3(side == SideId.Cyan ? -8f : 18f, 0f, 0f)));
}
