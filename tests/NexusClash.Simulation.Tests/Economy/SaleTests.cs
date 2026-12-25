using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Buildings that change hands, and the room Warehouses add.</summary>
public sealed class SaleTests
{
    private static readonly DefinitionId _mill = new("test_mill");
    private static readonly Vector3 _spot = new(0f, 0f, 0f);

    [Fact]
    public void ASoldBuildingWorksOnForItsNewOwnerAndItsPeopleGoHome()
    {
        Match match = TestLand.OnFlatGround(definitions: WithMill(), factions: [TestFactions.Clankers, TestFactions.Settlers]);
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-18f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(18f, 0f, 0f));
        EntityId mill = match.AddBuilding(SideId.Cyan, _mill, _spot);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(ore: 40));
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(ore: 40));
        EntityId worker = Crew(match, SideId.Cyan, TestMatches.Worker, mill);
        TestMatches.RunTicks(match, 5);

        Assert.True(Offer(match, SideId.Cyan, mill, 300).Succeeded);
        Assert.Equal(OrderRejection.PriceChanged, Buy(match, mill, 200).Rejection);
        long before = TestLand.CreditsOf(match, SideId.Cyan).Hundredths;
        Assert.True(Buy(match, mill, 300).Succeeded);

        Assert.Equal(before + 30_000, TestLand.CreditsOf(match, SideId.Cyan).Hundredths);
        Assert.Equal(SideId.Orange, match.GetBuilding(mill).Side);
        Assert.Empty(match.ForSale);
        Assert.Equal((TestLand.OpeningClaims - 1, 0), (match.ClaimsOf(SideId.Cyan), match.ClaimsInUseOf(SideId.Cyan)));
        Assert.Equal((TestLand.OpeningClaims + 1, 1), (match.ClaimsOf(SideId.Orange), match.ClaimsInUseOf(SideId.Orange)));

        // Cyan's Worker walks home. A Settler stands in for it, though no Settler could crew a mill of the Clankers'.
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(worker).Position.X < -12f, 15f));
        Assert.Equal(OrderRejection.NotOwned, TestOrders.For(match, MatchOrderKind.Crew, [worker], mill).Rejection);
        Crew(match, SideId.Orange, TestFactions.Settler, mill);
        Assert.True(TestMatches.RunUntil(match, () => match.Goods.Available(SideId.Orange, default, ShippedGoods.Metal) > 0, 20f));
        Assert.Equal(0, match.Goods.Available(SideId.Cyan, default, ShippedGoods.Metal));
    }

    [Fact]
    public void AWarehouseMakesRoomForWhatCostsMoreThanAStockpileHeldBefore()
    {
        Match match = TestLand.OnFlatGround();
        BuildingRecord hq = match.Definitions.GetBuilding(TestMatches.Hq);
        TestMatches.SetGoods(match, SideId.Cyan, hq.Cost);
        TestMatches.RunTicks(match, 1);
        Assert.False(TestMatches.GoodsOf(match, SideId.Cyan).Covers(hq.Cost));

        EntityId warehouse = match.AddBuilding(SideId.Cyan, TestLand.Warehouse, _spot);
        TestMatches.SetGoods(match, SideId.Cyan, hq.Cost);
        TestMatches.RunTicks(match, 1);
        Assert.True(TestMatches.GoodsOf(match, SideId.Cyan).Covers(hq.Cost));

        // Sold with the building, the room goes too.
        Offer(match, SideId.Cyan, warehouse, 1);
        Buy(match, warehouse, 1);
        TestMatches.RunTicks(match, 1);
        Assert.False(TestMatches.GoodsOf(match, SideId.Cyan).Covers(hq.Cost));
        Assert.Equal(TestEconomy.Room + TestLand.WarehouseRoom, match.RoomOf(SideId.Orange));
    }

    /// <summary>The Clankers and the Settlers, and a mill only the Clankers build and their Workers crew: 2 Ore make 1 Metal in 2 s.</summary>
    private static MatchDefinitions WithMill()
    {
        MatchDefinitions from = TestFactions.WithSettlers(TestLand.Definitions());
        BuildingRecord mill = from.GetBuilding(TestMatches.MetalFactory) with
        {
            Id = _mill,
            Places = 1,
            Crew = new CrewRecord { Members = [new CrewMemberRecord(TestMatches.Worker, 1f)] },
        };
        return from.With(
            buildings: [.. from.Buildings, mill],
            recipes: [.. from.Recipes, new FactoryRecipeRecord { Id = new("test_milling"), Factory = _mill, Inputs = ShippedGoods.Of(ore: 2), Outputs = ShippedGoods.Of(metal: 1), CycleSeconds = 2f }],
            factions: [.. from.Factions.Select(faction => faction.Id == TestFactions.Clankers ? faction with { Buildings = [.. faction.Buildings, _mill] } : faction)]);
    }

    private static EntityId Crew(Match match, SideId side, DefinitionId unit, EntityId building)
    {
        EntityId worker = match.SpawnUnit(side, unit, match.GetBuilding(building).Position + new Vector3(0f, 0f, 3f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [worker], building).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.Units.Any(other => other.Id == worker), 10f));
        return worker;
    }

    private static OrderOutcome Offer(Match match, SideId side, EntityId building, int price) =>
        TestMatches.Order(match, side, MatchOrder.OfferBuilding(side, building, price));

    private static OrderOutcome Buy(Match match, EntityId building, int price) =>
        TestMatches.Order(match, SideId.Orange, MatchOrder.BuyBuilding(SideId.Orange, building, price));
}
