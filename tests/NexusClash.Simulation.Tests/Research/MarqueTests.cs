using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Letters of Marque (<see cref="TakeCarts"/>): Orange's fighters take a Cart of Cyan's and drive it home.</summary>
public sealed class MarqueTests
{
    private static readonly DefinitionId _letters = new("letters_of_marque");

    /// <summary>The load is Orange's from the moment they have the Cart, comes home with it and is lost nowhere, and Cyan sees where it goes.</summary>
    [Fact]
    public void ATakenCartIsDrivenHomeWithItsLoad()
    {
        (Match match, EntityId home, EntityId cartId, EntityId line, EntityId fighter) = Begin(knows: true);
        CartState cart = TestCarts.CartOf(match, cartId);
        EntityId worker = cart.Puller;
        int load = cart.Amount;

        Assert.Equal(OrderRejection.None, Take(match, fighter, cartId));
        Assert.True(TestMatches.RunUntil(match, () => cart.Side == SideId.Orange, 40f), TestCarts.Describe(cart));

        Assert.Equal(new GoodAmount(TestCarts.Wood, load), cart.Load);
        Assert.Equal((EntityId.None, fighter), (cart.Line, cart.Puller));
        Assert.Null(match.Fleet!.CartOf(worker));
        Assert.Equal(0, match.Fleet.CountOn(match.Fleet.LineOf(line)!));
        Assert.Null(match.FindGoodsError());
        TestMatches.RunTicks(match, TickRate.TicksPerSecond * 2);
        CartView known = SeenBy(match, SideId.Cyan).Carts!.Carts.Single(seen => seen.Id == cartId);
        Assert.True(known.IsTaken);
        Assert.Null(known.Detail);

        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, home, TestCarts.Wood) == load, 60f), TestCarts.Describe(cart));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Null(match.FindGoodsError());
        Assert.True(match.IsUnitIdle(fighter));
        Assert.False(SeenBy(match, SideId.Orange).Carts!.Carts.Single(seen => seen.Id == cartId).IsTaken);
    }

    [Fact]
    public void OnlyThoseWithALetterTakeCarts()
    {
        (Match match, _, EntityId cart, _, EntityId fighter) = Begin(knows: false);

        Assert.Equal(OrderRejection.NeedsTechnology, Take(match, fighter, cart));
    }

    /// <summary>Among the white stones of a Map event nobody touches a Cart.</summary>
    [Fact]
    public void NobodyTakesACartAmongWhiteStones()
    {
        (Match match, _, EntityId cart, _, EntityId fighter) = Begin(knows: true);
        Assert.Equal(OrderRejection.None, Take(match, fighter, cart));
        match.LongEvents!.Rings.Add(new PeaceRing(EntityId.None, TestCarts.CartOf(match, cart).Position, 40f, Until: 0, IsArena: false));
        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);

        Assert.Equal(SideId.Cyan, TestCarts.CartOf(match, cart).Side);
        Assert.Equal(OrderRejection.KeptApartThere, Take(match, fighter, cart));
    }

    /// <summary>A match in which a loaded Cart of Cyan's is on the road past a Depot of Orange's, with a fighter of Orange's beside it.</summary>
    private static (Match Match, EntityId Home, EntityId Cart, EntityId Line, EntityId Fighter) Begin(bool knows)
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots(fogOfWar: true);
        // The middle of the road lay in the dark, so Cyan could only plan it.
        for (float x = -7.5f; x <= 15.5f; x++)
        {
            (int cellX, int cellZ) = TestRoads.CellOf(match, new Vector3(x, 0f, 14.5f));
            match.Roads!.Set(match.Roads.IndexOf(cellX, cellZ), RoadCell.Of(RoadKind.Dirt));
        }

        if (knows)
        {
            match.StageTechnologies(SideId.Orange, _letters);
        }

        EntityId home = match.AddBuilding(SideId.Orange, TestColonies.Depot, new Vector3(-2f, 0f, 16.5f));
        match.Stores!.At(home)!.Haulers = 0;
        EntityId line = TestCarts.Draw(match, west, east, TestCarts.Wood);
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.CartOf(match, cart) is { Load: not null, IsOnRoad: true, Position.X: > 1f }, 40f), TestCarts.Describe(TestCarts.CartOf(match, cart)));
        EntityId fighter = match.SpawnUnit(SideId.Orange, TestWatches.FighterOf(match), new Vector3(6f, 0f, 12f));
        TestMatches.RunTicks(match, 2);
        return (match, home, cart, line, fighter);
    }

    private static OrderRejection Take(Match match, EntityId fighter, EntityId cart) =>
        TestOrders.Submit(match, MatchOrderKind.TakeCart, SideId.Orange, [fighter], cart).Rejection;

    private static MatchView SeenBy(Match match, SideId side)
    {
        var writer = new PacketWriter();
        MatchViewCodec.Write(writer, Observer.Observe(match, Viewer.Of(side)));
        return MatchViewCodec.Read(new PacketReader(writer.ToArray()));
    }
}
