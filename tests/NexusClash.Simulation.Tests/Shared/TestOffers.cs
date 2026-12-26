using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// Two neighbours who can trade: Cyan with a Depot full of Wood, a Cart and somebody to pull it, and Orange with a Market Post and a Depot full
/// of Ore. A Dirt road joins all three.
/// </summary>
internal sealed class TestOffers
{
    public static readonly DefinitionId MarketPost = new("market_post");
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    private TestOffers(Match match, EntityId store, EntityId post, EntityId theirStore, EntityId cart) =>
        (Match, Store, Post, TheirStore, Cart) = (match, store, post, theirStore, cart);

    public Match Match { get; }

    /// <summary>The Depot of Cyan.</summary>
    public EntityId Store { get; }

    /// <summary>The Market Post and the Depot of Orange.</summary>
    public EntityId Post { get; }
    public EntityId TheirStore { get; }

    /// <summary>The Cart of Cyan.</summary>
    public EntityId Cart { get; }

    public CartState CartState => TestCarts.CartOf(Match, Cart);

    /// <param name="haulers">How many Workers of Orange haul between its Depot and its Market Post.</param>
    public static TestOffers Begin(int haulers = 0, bool fogOfWar = false, params string[] changes)
    {
        Match match = TestRoads.BeginAtOnce(fogOfWar, changes);
        match.AddBuilding(Orange, match.FactionOf(Orange).Hq, new Vector3(22f, 0f, -14f));
        EntityId store = AddDepot(match, Cyan, new Vector3(-10f, 0f, 14f), TestCarts.Wood);
        EntityId post = match.AddBuilding(Orange, MarketPost, new Vector3(8f, 0f, 14f));
        EntityId theirs = AddDepot(match, Orange, new Vector3(8f, 0f, 4f), TestCarts.Ore);
        match.Stores!.At(theirs)!.Haulers = haulers;
        TestMatches.RunTicks(match, 1);
        TestRoads.Lay(match, RoadKind.Dirt, new Vector3(-7.5f, 0f, 14.5f), new Vector3(5.5f, 0f, 14.5f));
        TestRoads.Lay(match, RoadKind.Dirt, new Vector3(3.5f, 0f, 14.5f), new Vector3(3.5f, 0f, 4.5f));
        TestRoads.Lay(match, RoadKind.Dirt, new Vector3(3.5f, 0f, 4.5f), new Vector3(5.5f, 0f, 4.5f));
        EntityId cart = match.AddCart(Cyan, store);
        TestColonies.WorkerBeside(match, store, new Vector3(0f, 0f, 3f));
        for (int i = 0; i < haulers; i++)
        {
            match.SpawnUnit(Orange, TestColonies.WorkerOf(match), new Vector3(12f, 0f, 6f + i));
        }

        return new TestOffers(match, store, post, theirs, cart);
    }

    /// <summary>So much Wood for so much Ore.</summary>
    public static OfferTerms WoodForOre(int wood, int ore, int times = 1, OfferRisk risk = OfferRisk.Sender) =>
        new(Orange, [OfferItem.Of(TestCarts.Wood, wood)], [OfferItem.Of(TestCarts.Ore, ore)], times, risk);

    /// <summary>Cyan offers, Orange says yes, and Orange has its part on the counter unless it is to be brought by <paramref name="hauled"/>.</summary>
    public EntityId Agree(OfferTerms terms, bool hauled = false)
    {
        OrderOutcome made = Make(terms);
        Assert.True(made.Succeeded, $"No offer: {made.Rejection}.");
        OrderOutcome yes = Answer(made.Created);
        Assert.True(yes.Succeeded, $"No deal: {yes.Rejection}.");
        if (!hauled && OfferTerms.GoodOf(terms.Asks) is GoodAmount part)
        {
            SetOut(part.Amount * terms.Times);
        }

        return Assert.Single(OffersOf(Cyan).Deals).Id;
    }

    /// <summary>Puts so much Ore of Orange's Depot on its counter.</summary>
    public void SetOut(int amount)
    {
        Match.Stores!.Note(GoodsFlow.Used, [new GoodAmount(TestCarts.Ore, Match.Stores.TakeSupply(TheirStore, TestCarts.Ore, amount))]);
        Match.StageGoods(Post, StoreRole.Counter, [new GoodAmount(TestCarts.Ore, amount)]);
    }

    /// <summary>Takes a piece out of the only road between the two, or lays it again.</summary>
    public void CutRoad()
    {
        (int x, int z) = TestRoads.CellOf(Match, new Vector3(-2.5f, 0f, 14.5f));
        Match.Roads!.Set(Match.Roads.IndexOf(x, z), default);
    }

    public void LayRoad() => TestRoads.Lay(Match, RoadKind.Dirt, new Vector3(-7.5f, 0f, 14.5f), new Vector3(3.5f, 0f, 14.5f));

    public OrderOutcome Make(OfferTerms terms, SideId by = Cyan) => TestMatches.Order(Match, by, MatchOrder.MakeOffer(by, terms));

    public OrderOutcome Answer(EntityId offer, bool isYes = true, SideId by = Orange) => TestMatches.Order(Match, by, MatchOrder.AnswerOffer(by, offer, isYes));

    public OffersView OffersOf(SideId side) => TestTiers.SideAsSeenBy(Match, side, side).Offers!;

    /// <summary>What the Side has of a Good wherever it can use it, with what is on its Carts, on the counter of its Market Post, at the other one for it and in the hands of its Workers.</summary>
    public int Has(SideId side, DefinitionId good) =>
        Match.Goods.Available(side, GoodsContext.SideWide, good)
        + Match.Fleet!.Carts.Where(cart => cart.Side == side && cart.Load?.Good == good).Sum(cart => cart.Amount)
        + Match.Units.Where(unit => unit.Side == side && unit.Gathering?.CargoType == good).Sum(unit => unit.Gathering!.CargoAmount)
        + (side == Orange ? Match.Stores!.HeldAt(Post, StoreRole.Counter, good) : 0)
        + Match.Dealings!.Deals.Where(deal => deal.Driver == side).Sum(deal => (deal.Brings.Good == good ? deal.Brought + deal.ToReturn : 0) + (deal.Fetches?.Good == good ? deal.Bought : 0));

    /// <summary>Runs until <paramref name="isDone"/> says so; fails with what the Cart and the deal are at after <paramref name="maxSeconds"/>.</summary>
    public void RunUntil(Func<bool> isDone, float maxSeconds) => Assert.True(TestMatches.RunUntil(Match, isDone, maxSeconds),
        $"{string.Join("; ", OffersOf(Cyan).Deals)} {(Match.Fleet!.Find(Cart) is { } cart ? TestCarts.Describe(cart) : "The Cart is gone.")}");

    private static EntityId AddDepot(Match match, SideId side, Vector3 at, DefinitionId good)
    {
        EntityId depot = match.AddBuilding(side, TestColonies.Depot, at);
        match.Stores!.At(depot)!.Haulers = 0;
        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(good, 100)]);
        return depot;
    }
}
