using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Free Port (<see cref="OpenPorts"/>): a Market Post of the third Side, where Cyan with its Wood and Orange with its Ore can both drive to.</summary>
public sealed class FreePortTests
{
    private static readonly DefinitionId _port = new("free_port");

    /// <summary>Neither has a Market Post. Both send their Carts to the port, one piece in ten stays there, and each of the three has what it should.</summary>
    [Fact]
    public void TwoOthersTradeAtThePortAndOnePieceInTenStays()
    {
        (Match match, EntityId post, EntityId ours, EntityId theirs) = Begin();
        SideId host = match.GetBuilding(post).Side;
        OfferTerms terms = new(SideId.Orange, [OfferItem.Of(TestCarts.Wood, 30)], [OfferItem.Of(TestCarts.Ore, 20)], 2, OfferRisk.Sender);
        Assert.Equal(OrderRejection.NeedsMarketPost, Offer(match, terms).Rejection);

        Assert.Equal(OrderRejection.None, TestMatches.Order(match, host, MatchOrder.SetPort(host, post, opens: true)).Rejection);
        match.GetBuilding(post).Conditions.Break();
        Assert.Equal(OrderRejection.NeedsMarketPost, Offer(match, terms).Rejection);
        match.GetBuilding(post).Conditions.Mend();
        OrderOutcome made = Offer(match, terms);
        Assert.True(made.Succeeded, $"No offer: {made.Rejection}.");
        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.AnswerOffer(SideId.Orange, made.Created, isYes: true)).Succeeded);
        Assert.Equal((true, host), Offers(match, SideId.Orange).Deals.Select(deal => (deal.IsDriver, deal.Port!.Value)).Single());

        Assert.True(TestMatches.RunUntil(match, () => match.Dealings!.Deals.Count == 0 && match.Fleet!.Carts.All(cart => cart.Load == null), 300f), string.Join("; ", Offers(match, SideId.Cyan).Deals));

        Assert.Equal((40, 36), (TestCarts.HeldAt(match, ours, TestCarts.Wood), TestCarts.HeldAt(match, ours, TestCarts.Ore)));
        Assert.Equal((60, 54), (TestCarts.HeldAt(match, theirs, TestCarts.Ore), TestCarts.HeldAt(match, theirs, TestCarts.Wood)));
        Assert.Equal((6, 4), (TestColonies.In(match, post, StoreRole.OutTray)[TestCarts.Wood], TestColonies.In(match, post, StoreRole.OutTray)[TestCarts.Ore]));
        Assert.Equal((1, 1), (Offers(match, SideId.Cyan).Partners.Single(partner => partner.Side == SideId.Orange).Kept, Offers(match, SideId.Orange).Partners.Single(partner => partner.Side == SideId.Cyan).Kept));
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>The two needn't meet there while one has a Market Post of its own by the road, but an offer can say so. It goes when the port does.</summary>
    [Fact]
    public void AnOfferCanNameThePortWhereTheTwoMeet()
    {
        (Match match, EntityId post, _, _) = Begin();
        SideId host = match.GetBuilding(post).Side;
        match.AddBuilding(SideId.Orange, TestOffers.MarketPost, new Vector3(-3f, 0f, 17f));
        OfferTerms usual = new(SideId.Orange, [OfferItem.Of(TestCarts.Wood, 30)], [OfferItem.Of(TestCarts.Ore, 20)]);
        Assert.Equal(OrderRejection.NoRoadBetween, Offer(match, usual with { Port = host }).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, host, MatchOrder.SetPort(host, post, opens: true)).Rejection);
        PartnerView partner = Offers(match, SideId.Cyan).Partners.Single(each => each.Side == SideId.Orange);
        Assert.Equal((null, host), (partner.Port, partner.CommonPort));

        EntityId made = Offer(match, usual with { Port = host }).Created;
        Assert.Equal((host, host), (Offers(match, SideId.Orange).Open.Single().Terms.Port, Offers(match, SideId.Orange).Open.Single().Port));
        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.AnswerOffer(SideId.Orange, made, isYes: true)).Succeeded);
        Assert.Equal((true, host), Offers(match, SideId.Orange).Deals.Select(deal => (deal.IsDriver, deal.Port!.Value)).Single());

        made = Offer(match, usual).Created;
        Assert.Null(Offers(match, SideId.Orange).Open.Single().Port);
        TestMatches.Order(match, SideId.Orange, MatchOrder.AnswerOffer(SideId.Orange, made, isYes: false));
        Assert.Equal(OrderRejection.InvalidOrder, Offer(match, usual with { Port = SideId.Orange }).Rejection);
    }

    /// <summary>Enemies who stand next to each other in the circle, its owner's too, leave each other alone, and fight again once it is closed.</summary>
    [Fact]
    public void NobodyDoesHarmInTheCircle()
    {
        (Match match, EntityId post, _, _) = Begin();
        SideId host = match.GetBuilding(post).Side;
        DefinitionId fighter = TestWatches.FighterOf(match);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, host, MatchOrder.SetPort(host, post, opens: true)).Rejection);
        Vector3 beside = match.GetBuilding(post).Position + new Vector3(0f, 0f, -4f);
        EntityId own = match.SpawnUnit(host, fighter, beside);
        EntityId guest = match.SpawnUnit(SideId.Cyan, fighter, beside + new Vector3(1.5f, 0f, 0f));
        TestMatches.RunTicks(match, 2);

        Assert.Equal(OrderRejection.InFreePort, TestOrders.Submit(match, MatchOrderKind.Attack, host, [own], guest).Rejection);
        Assert.Equal(OrderRejection.InFreePort, TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [guest], post).Rejection);
        Assert.Equal(OrderRejection.InFreePort, TestOrders.Submit(match, MatchOrderKind.Steal, SideId.Cyan, [guest], post).Rejection);
        Assert.Equal(OrderRejection.FightersAtPort, TestMatches.Order(match, host, MatchOrder.SetPort(host, post, opens: false)).Rejection);
        TestResearch.Run(match, 10);
        Assert.Equal(match.GetUnit(own).MaxHp, match.GetUnit(own).Hp);
        Assert.Equal(match.GetUnit(guest).MaxHp, match.GetUnit(guest).Hp);
    }

    private static OrderOutcome Offer(Match match, OfferTerms terms) => TestMatches.Order(match, SideId.Cyan, MatchOrder.MakeOffer(SideId.Cyan, terms));

    private static OffersView Offers(Match match, SideId side) => TestTiers.SideAsSeenBy(match, side, side).Offers!;

    /// <summary>Three Sides: the Market Post of the last in the middle of a road between Depots of the other two, each with a Cart and somebody to pull it.</summary>
    private static (Match Match, EntityId Post, EntityId Ours, EntityId Theirs) Begin()
    {
        EnvironmentRecord world = ShippedDefinitions.Create().EnvironmentOrDefault(TestColonies.ForestWorld).PlayedIn(TestColonies.Mode);
        MatchStartSettings settings = new(MatchFormat.FreeForAllThree, 7) { Mode = TestColonies.Mode, Environment = world.Id, Factions = [.. Enumerable.Repeat(TestFactions.Clankers, 3)], FogOfWar = false, MapSize = new Vector2(64f, 64f) };
        Match match = new(settings, ShippedDefinitions.Create().ReachableBy([TestFactions.Clankers], world.RawResources.Select(raw => raw.Good), TestColonies.Mode, world), TestMaps.FlatPathfinder(64, 64));
        SideId host = MatchFormats.Sides(MatchFormat.FreeForAllThree)[2];
        Vector3[] hqs = [new(-22f, 0f, -14f), new(22f, 0f, -14f), new(0f, 0f, -24f)];
        for (int i = 0; i < hqs.Length; i++)
        {
            SideId side = MatchFormats.Sides(MatchFormat.FreeForAllThree)[i];
            match.StageTier(side, LongTiers.Capital);
            match.Stores!.At(match.AddBuilding(side, match.FactionOf(side).Hq, hqs[i]))!.Haulers = 0;
        }

        match.StageTechnologies(host, _port);
        EntityId post = match.AddBuilding(host, TestOffers.MarketPost, new Vector3(3f, 0f, 14f));
        EntityId ours = Depot(match, SideId.Cyan, new Vector3(-10f, 0f, 14f), TestCarts.Wood);
        EntityId theirs = Depot(match, SideId.Orange, new Vector3(16f, 0f, 14f), TestCarts.Ore);
        for (float x = -7.5f; x <= 13.5f; x += x is 0.5f ? 5f : 1f)
        {
            (int cellX, int cellZ) = TestRoads.CellOf(match, new Vector3(x, 0f, 14.5f));
            match.Roads!.Set(match.Roads.IndexOf(cellX, cellZ), RoadCell.Of(RoadKind.Dirt));
        }

        TestMatches.RunTicks(match, 2);
        return (match, post, ours, theirs);
    }

    private static EntityId Depot(Match match, SideId side, Vector3 at, DefinitionId good)
    {
        EntityId depot = match.AddBuilding(side, TestColonies.Depot, at);
        match.Stores!.At(depot)!.Haulers = 0;
        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(good, 100)]);
        match.AddCart(side, depot);
        match.SpawnUnit(side, TestColonies.WorkerOf(match), at + new Vector3(0f, 0f, 3f));
        return depot;
    }
}
