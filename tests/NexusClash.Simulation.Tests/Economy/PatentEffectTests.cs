using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>What the effects of single Patents do, each in a match in which one Side has been given it.</summary>
public sealed class PatentEffectTests
{
    /// <summary>A rival's Station saves the owner's Kitchen Ore as one of its own would, and a rival's chimney doesn't slow it. The preview of the building says so too.</summary>
    [Fact]
    public void RivalsBuildingsAreGoodNeighboursAndTheirChimneysBotherNobody()
    {
        CardRecord card = TestPatents.Card(TestPatents.First, new WelcomeRivalNeighbours());
        Match match = TestNeighbourhood.OnFlatGround(definitions: TestNeighbourhood.NeighbourDefinitions(TestNeighbourhood.Economy with { Patents = TestPatents.Patents(card) }));
        EntityId rival = match.AddBuilding(SideId.Orange, TestMatches.OreStation, TestNeighbourhood.East);
        match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, TestNeighbourhood.West);
        match.GivePatent(TestPatents.First, SideId.Cyan);
        ValueList<NeighbourEffect> forecast = NeighbourhoodForecast.Of(
            TestDeals.Seen(match, SideId.Cyan), match.Definitions, match.Settings, SideId.Cyan, TestNeighbourhood.Kitchen, TestNeighbourhood.Middle, BuildRotation.Deg0);

        BuildingState kitchen = match.GetBuilding(match.AddBuilding(SideId.Cyan, TestNeighbourhood.Kitchen, TestNeighbourhood.Middle));

        Assert.Equal([new GoodNeighbour(rival, ShippedGoods.Ore)], match.GoodNeighboursOf(kitchen));
        Assert.False(match.IsSmoked(kitchen));
        Assert.Contains(new NeighbourEffect(rival, NeighbourEffectKind.HelpsNew, ShippedGoods.Ore), forecast);
        Assert.DoesNotContain(forecast, effect => effect.IsBad);

        // The rival gets nothing out of it, and a chimney of the owner's own still smokes.
        BuildingState theirs = match.GetBuilding(match.AddBuilding(SideId.Orange, TestNeighbourhood.Kitchen, TestNeighbourhood.South));
        Assert.Empty(match.GoodNeighboursOf(theirs));
        match.AddBuilding(SideId.Cyan, TestMatches.MetalFactory, TestNeighbourhood.North);
        Assert.True(match.IsSmoked(kitchen));
    }

    /// <summary>A Share its holder has by the clause costs half as much again as another held one; an open one and what anybody else holds cost what they did.</summary>
    [Fact]
    public void AShareItsOwnerHoldsCostsMoreToTake()
    {
        Match match = TestPatents.OnFlatGround(patents: TestPatents.Patents(TestPatents.Card(TestPatents.First, new RaiseHeldSharePrice(1500))));
        match.GivePatent(TestPatents.First, SideId.Cyan);
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Lime, 1);
        TestLand.RunSeconds(match, 1);
        SharePrices prices = match.SharePricesOf(SideId.Lime)!.Value;
        Credits raised = new(prices.Open.Hundredths * 3);
        Assert.Equal((prices.Open, prices.Held, raised), (match.SharePriceOf(SideId.Lime, null), match.SharePriceOf(SideId.Lime, SideId.Lime), match.SharePriceOf(SideId.Lime, SideId.Cyan)));

        Credits before = TestLand.CreditsOf(match, SideId.Orange);
        Assert.Equal(OrderRejection.PriceChanged, Buy(prices.Held));
        Assert.Equal(OrderRejection.None, Buy(raised));
        Assert.Equal(raised, before - TestLand.CreditsOf(match, SideId.Orange));

        OrderRejection Buy(Credits most) => TestMatches.Order(match, SideId.Orange, MatchOrder.BuyShare(SideId.Orange, SideId.Lime, SideId.Cyan, most)).Rejection;
    }
}
