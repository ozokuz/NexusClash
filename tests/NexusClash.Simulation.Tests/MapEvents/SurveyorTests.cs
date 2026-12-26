using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Surveyor's kind of contest: Workers have to be at a stake as it is planted, and stay.</summary>
public sealed class SurveyorTests
{
    private const int Close = TestMapEvents.FirstCall + 80;

    private static readonly MapEventsRecord _events = TestMapEvents.With(new MapEventRecord
    {
        Id = new("test_stakes"),
        RumourSeconds = TestMapEvents.Rumour,
        StaySeconds = Close - TestMapEvents.FirstCall,
        Places = [PlaceSharing.Everyone],
        MostPlaces = 3,
        LeastPlaces = 2,
        Contest = new PlantStakes([1, 1, 2], LeadSeconds: 12, WaitSeconds: 3, LongestLegSeconds: 30, TestMatches.Worker),
        Rewards = [new StakesToClaims(ClaimCredits: 100, SalePrice: 120)],
        Unanswered = [new StakesToClaims(ClaimCredits: 100, SalePrice: 120)],
    });

    [Fact]
    public void WhoeverStandsAtAStakeToTheEndGetsItsClaimsAndTheRestIsSold()
    {
        Match match = Staked(out EntityId[] cyan, out EntityId[] orange);
        Assert.Equal(OrderRejection.None, Send(match, SideId.Cyan, 0, cyan[0]));
        Assert.Equal(OrderRejection.None, Send(match, SideId.Cyan, 2, cyan[1]));
        Assert.Equal(OrderRejection.None, Send(match, SideId.Orange, 2, orange[0]));
        Assert.True(TestMatches.RunUntil(match, () => Stakes(match)[0].IsPlanted, 40f));
        Assert.Equal(OrderRejection.TooLateThere, Send(match, SideId.Orange, 0, orange[1]));
        TestMapEvents.RunTo(match, Close + 1);

        Assert.Equal([TestLand.OpeningClaims + 2, TestLand.OpeningClaims + 1], new[] { SideId.Cyan, SideId.Orange }.Select(match.ClaimsOf));
        MapEventsView after = TestMapEvents.Seen(match, SideId.Orange);
        Assert.Equal([new MapEventShare(SideId.Cyan, 2, 1, default, Claims: 2), new MapEventShare(SideId.Orange, 1, 2, default, Claims: 1)], after.Last!.Sides);
        Assert.Equal((1, Credits.Of(120)), (after.SpareClaims, after.SpareClaimPrice));

        Credits before = TestLand.CreditsOf(match, SideId.Orange);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.BuyClaim(SideId.Orange)).Rejection);
        Assert.Equal(OrderRejection.NoClaimForSale, TestMatches.Order(match, SideId.Cyan, MatchOrder.BuyClaim(SideId.Cyan)).Rejection);
        Assert.Equal((TestLand.OpeningClaims + 2, before - Credits.Of(120)), (match.ClaimsOf(SideId.Orange), TestLand.CreditsOf(match, SideId.Orange)));
    }

    /// <summary>One Claim can't be cut: each of the two is paid half of it.</summary>
    [Fact]
    public void OneWorkerIsEnoughToHoldAStakeAndAClaimThatDoesNotDivideIsPaidOut()
    {
        Match match = Staked(out EntityId[] cyan, out EntityId[] orange);
        Send(match, SideId.Cyan, 1, cyan);
        Send(match, SideId.Orange, 1, orange[0]);
        Assert.True(TestMatches.RunUntil(match, () => Stakes(match)[1].IsPlanted, 80f));
        Assert.Equal([SideId.Cyan, SideId.Orange], Stakes(match)[1].Holders);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, cyan[..1], new Vector3(20f, 0f, 20f), -1f, 0.5f));
        Assert.Equal([SideId.Cyan, SideId.Orange], Stakes(match)[1].Holders);

        TestKeyframes.AssertPlaysOn(match, Create, each => TestMatches.RunTicks(each, 80 * TickRate.TicksPerSecond));

        Assert.Equal([Credits.Of(50), Credits.Of(50)], TestMapEvents.Seen(match, null).Last!.Sides.Select(share => share.Paid));
    }

    private static ValueList<EventStakeView> Stakes(Match match) => ((PlantStakesView)TestMapEvents.Seen(match, SideId.Orange).Current!.Contest!).Stakes;

    private static OrderRejection Send(Match match, SideId side, int spot, params EntityId[] units) =>
        TestMatches.Order(match, side, MatchOrder.AttendEvent(side, units, TestMapEvents.Seen(match, null).Current!.Id, spot)).Rejection;

    private static Match Create()
    {
        Match match = TestMapEvents.OnFlatGround(_events);
        match.AddEventGround(new Vector3(-18f, 0f, -14f), 4);
        match.AddEventGround(new Vector3(18f, 0f, -14f), 4);
        return match;
    }

    private static Match Staked(out EntityId[] cyan, out EntityId[] orange)
    {
        Match match = Create();
        cyan = TestMapEvents.Workers(match, SideId.Cyan, 2);
        orange = TestMapEvents.Workers(match, SideId.Orange, 2);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        return match;
    }
}
