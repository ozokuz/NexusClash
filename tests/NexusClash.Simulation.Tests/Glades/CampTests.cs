using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>Camps in an open Glade: where they stand, how their bars race, and what the Choices of the Warm Stove bring.</summary>
public sealed class CampTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    [Fact]
    public void ACampStandsOnlyInAnOpenGladeAndNothingElseDoes()
    {
        Match match = TestGlades.Begin();
        Vector3 inside = TestGlades.Middle + new Vector3(-3f, 0f, 3f);
        PlacementRejection At(DefinitionId building, Vector3 where)
        {
            PlacementRejection answer = match.CheckPlacement(Cyan, building, where).Rejection;
            MatchView view = Observer.Observe(match, Viewer.Of(Cyan));
            Assert.Equal(answer, PlacementPreview.Check(view, match.Definitions, match.Settings, Cyan, building, where).Rejection);
            return answer;
        }

        Assert.Equal((PlacementRejection.NeedsOpenGlade, PlacementRejection.NeedsOpenGlade), (At(TestGlades.Camp, inside), At(TestGlades.Camp, new Vector3(-10f, 0f, 14f))));
        TestGlades.CutIn(match, Cyan, TestGlades.Workers(match, Cyan, 3));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond * 2);
        Assert.Equal((PlacementRejection.None, PlacementRejection.InGlade), (At(TestGlades.Camp, inside), At(TestColonies.Depot, inside)));
        Assert.Equal(PlacementRejection.NeedsOpenGlade, At(TestGlades.Camp, TestGlades.Middle));
        TestGlades.AddCamp(match, Cyan);
        Assert.Equal(PlacementRejection.BuildingLimitReached, At(TestGlades.Camp, inside + new Vector3(6f, 0f, 0f)));
    }

    /// <summary>Cyan leaves at 80 per cent, and Orange, which works for the same, finishes that bar and gets everything.</summary>
    [Fact]
    public void AnAlmostFullBarIsFinishedByWhoComesNext()
    {
        Match match = TestGlades.Begin();
        EntityId[] cyan = TestGlades.Workers(match, Cyan, 4);
        TestGlades.CutIn(match, Cyan, cyan);
        EntityId[] orange = TestGlades.Workers(match, Orange, 4);
        TestGlades.CutIn(match, Orange, orange);
        (EntityId ours, EntityId theirs) = (TestGlades.AddCamp(match, Cyan), TestGlades.AddCamp(match, Orange));
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, ours, TestGlades.Strip));
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Orange, theirs, TestGlades.Strip));
        TestGlades.Crew(match, Cyan, ours, cyan);
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.CampOf(match, Cyan).FilledPerMille >= 800, 90f));
        TestMatches.Order(match, Cyan, MatchOrder.ReleaseCrew(Cyan, ours, cyan));

        TestMatches.RunTicks(match, TickRate.TicksPerSecond * 20);
        Assert.InRange(TestGlades.CampOf(match, Cyan).FilledPerMille, 800, 850);
        TestGlades.Crew(match, Orange, theirs, orange);
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).Content!.IsOver, 16f), "Orange began from nothing.");

        Assert.Equal([(TestGlades.Strip, Orange)], TestGlades.Seen(match).Content!.Answers.Select(answer => (answer.Choice, answer.Side)));
        Assert.True(TestColonies.In(match, theirs, StoreRole.OutTray).Total > 0);
        Assert.Equal(0, TestColonies.In(match, ours, StoreRole.OutTray).Total);
        Assert.Equal([new DefinitionId("trappers")], TestDeals.Seen(match, Orange).Glades!.Grudges);
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void ABarNobodyComesBackToGoesDownAgain()
    {
        Match match = TestGlades.Begin();
        EntityId[] cyan = TestGlades.Workers(match, Cyan, 4);
        TestGlades.CutIn(match, Cyan, cyan);
        EntityId camp = TestGlades.AddCamp(match, Cyan);
        TestGlades.Choose(match, Cyan, camp, TestGlades.Strip);
        TestGlades.Crew(match, Cyan, camp, cyan);
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.CampOf(match, Cyan).FilledPerMille >= 100, 30f));
        TestMatches.Order(match, Cyan, MatchOrder.ReleaseCrew(Cyan, camp, cyan));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond * (match.Mode.Glades!.Camp!.StandsSeconds + 15));
        Assert.Equal(0, TestGlades.CampOf(match, Cyan).FilledPerMille);
    }

    /// <summary>One card offers it, one click accepts: each brings half the price into its own Camp, and both get what it gives.</summary>
    [Fact]
    public void TwoSidesShareAChoiceOverAnOffer()
    {
        Match match = TestGlades.Begin();
        EntityId[] cyan = TestGlades.Workers(match, Cyan, 2);
        TestGlades.CutIn(match, Cyan, cyan);
        EntityId[] orange = TestGlades.Workers(match, Orange, 2);
        TestGlades.CutIn(match, Orange, orange);
        EntityId glade = TestGlades.Seen(match).Id;
        OfferTerms terms = new(Orange, [OfferItem.Share(TestGlades.Gift, glade)], [], 1, OfferRisk.Sender);
        Assert.Equal(OrderRejection.NeedsBothCamps, TestMatches.Order(match, Cyan, MatchOrder.MakeOffer(Cyan, terms)).Rejection);
        (EntityId ours, EntityId theirs) = (TestGlades.AddCamp(match, Cyan), TestGlades.AddCamp(match, Orange));
        OrderOutcome made = TestMatches.Order(match, Cyan, MatchOrder.MakeOffer(Cyan, terms));
        Assert.Equal(OrderRejection.None, made.Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Orange, MatchOrder.AnswerOffer(Orange, made.Created, isYes: true)).Rejection);

        GoodAmount whole = TestGlades.Seen(match).Content!.Choices.Single(choice => choice.Id == TestGlades.Gift).Price[0];
        GoodAmount half = whole with { Amount = (whole.Amount + 1) / 2 };
        Assert.Equal([half], TestGlades.CampOf(match, Orange).Needs);
        TestGlades.Bring(match, ours, half.Good, half.Amount);
        TestGlades.Crew(match, Cyan, ours, cyan);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond * 3);
        Assert.Equal(0, TestGlades.CampOf(match, Cyan).FilledPerMille);
        TestGlades.Bring(match, theirs, half.Good, half.Amount);
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).Content!.IsOver, 30f));

        Assert.Equal((Cyan, Orange), (TestGlades.Seen(match).Content!.Answers[0].Side, TestGlades.Seen(match).Content!.Answers[0].Partner!.Value));
        Assert.Equal((0, 0), (TestColonies.In(match, ours, StoreRole.InTray).Total, TestColonies.In(match, theirs, StoreRole.InTray).Total));
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>The house is Cyan's, with beds in it, and its owner spoils the mood until Cyan finishes one more home.</summary>
    [Fact]
    public void WhoeverMovesInHasTheOwnerOnTheStepsUntilItBuildsAHome()
    {
        Match match = TestGlades.Begin(fogOfWar: true);
        EntityId[] cyan = TestGlades.Workers(match, Cyan, 2);
        TestGlades.CutIn(match, Cyan, cyan);
        EntityId camp = TestGlades.AddCamp(match, Cyan);
        TestGlades.Choose(match, Cyan, camp, TestGlades.MoveIn);
        TestGlades.Crew(match, Cyan, camp, cyan);
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).Content!.IsOver, 40f));
        BuildingState house = match.Buildings.Single(building => building.Definition == new DefinitionId("trapper_house"));
        Assert.Equal((Cyan, true), (house.Side, Vector3.Distance(house.Position, TestGlades.Middle) < 1f));
        Assert.Equal([new GladeGuestView(Cyan, new DefinitionId("old_pell"))], TestDeals.Seen(match, Cyan).Glades!.Guests);

        // It would tell a rival what was inside.
        Assert.Empty(TestDeals.Seen(match, Orange).Glades!.Guests);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Contains(match.MoodOf(Cyan)!.Causes!, cause => cause.Kind == MoodCauseKind.Guest);

        DefinitionId home = match.FactionOf(Cyan).Buildings.First(id => match.Definitions.GetBuilding(id).Housing > 0);
        TestColonies.Construct(match, home, new Vector3(-20f, 0f, 12f), TestColonies.WorkersOf(match)[..4]);
        Assert.Empty(TestDeals.Seen(match, Cyan).Glades!.Guests);
    }
}
