using System;
using System.Collections.Immutable;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Reasons;

/// <summary>What keeps the Carts of a line from bringing a Good from one Depot's circle into another's, down to the crossing where they stand.</summary>
internal static class LineReasons
{
    /// <summary>How many Carts one behind the other it looks past for the crossing they wait for.</summary>
    private const int LongestQueue = 100;

    /// <summary>What a Cart with the Good on it says goes before what haulers have in hand or what lies elsewhere.</summary>
    public static ImmutableArray<ReasonRule> UnderWay { get; } = [ReasonRule.OfGood(QuestionKind.Lacks, OnACart)];

    public static ImmutableArray<ReasonRule> Rules { get; } = [ReasonRule.OfGood(QuestionKind.NotCarried, ByLine)];

    private static Answer? OnACart(ReasonSearch search, Question question, DefinitionId wanted)
    {
        if (search.Match.Fleet is not CartFleet fleet || CircleReasons.DepotOf(search, question.At) is not { Depot: GoodsStore store } depot
            || depot.Building == question.At || search.Stores.At(question.At) is not BuildingStores taker)
        {
            return null;
        }

        int good = search.Stores.IndexOf(wanted);
        if ((taker.Site ?? taker.InTray)?.Coming(good) > 0 || store.Fetchable(good) > 0)
        {
            return null;
        }

        (int carts, Answer? trouble) = MostOf(search, fleet, cart => cart.Side == search.Side && cart.Load?.Good == question.Good && cart.Goal == depot.Building);
        return carts == 0 ? null : trouble ?? Comes(depot.Building, question.Good);
    }

    /// <summary>
    /// How many Carts <paramref name="isMeant"/> picks, and what holds most of them up; null while at least half of them get on.
    /// In a jam there is always one that moves just now.
    /// </summary>
    private static (int Carts, Answer? Trouble) MostOf(ReasonSearch search, CartFleet fleet, Func<CartState, bool> isMeant)
    {
        (int carts, int held) = (0, 0);
        Answer? first = null;
        foreach (CartState cart in fleet.Carts)
        {
            if (isMeant(cart))
            {
                carts++;
                Answer? trouble = TroubleOf(search, fleet, cart);
                held += trouble == null ? 0 : 1;
                first ??= trouble;
            }
        }

        return (carts, held * 2 > carts ? first : null);
    }

    /// <summary>A line carries it between the two circles: why does none of its Carts bring any?</summary>
    private static Answer? ByLine(ReasonSearch search, Question question, DefinitionId wanted)
    {
        if (search.Match.Fleet is not CartFleet fleet
            || CircleReasons.DepotOf(search, question.From) is not BuildingStores from || CircleReasons.DepotOf(search, question.At) is not BuildingStores to
            || from == to || LineBetween(search, fleet, from.Building, to.Building, wanted) is not CartLine line)
        {
            return null;
        }

        ReasonStep ends = new(ReasonKind.CartComes, from.Building) { Other = to.Building, Good = question.Good };
        int good = search.Stores.IndexOf(wanted);
        int lies = search.Stores.FetchableAt(from.Building, wanted);
        if (fleet.CountOn(line) == 0)
        {
            return new Answer(ends with { Kind = ReasonKind.LineWithoutCarts, Good = null }) { Helps = [MoreCarts(search, fleet, line)] };
        }

        if (HaulerReasons.NoRoomFor(search, to.Building, wanted) is Answer noRoom)
        {
            return WorkshopReasons.WasteUnwanted(search, question with { At = to.Building }) ?? noRoom;
        }

        return MostOf(search, fleet, cart => cart.Line == line.Id).Trouble
            ?? (from.KeepOf(good) is > 0 and int keep && lies > 0 && lies <= keep
                ? new Answer(ends with { Kind = ReasonKind.KeepReached, Amount = keep }) { Helps = [MatchOrder.SetKeep(search.Side, from.Building, wanted, 0)] }
                : lies == 0 && from.Building != question.From
                ? new Answer(ends with { Kind = ReasonKind.GoesByLine }, question with { At = from.Building })
                : Comes(from.Building, question.Good));
    }

    private static Answer Comes(EntityId at, DefinitionId? good) => new(new ReasonStep(ReasonKind.CartComes, at) { Good = good }, Weight: StandstillWeight.Passing);

    private static CartLine? LineBetween(ReasonSearch search, CartFleet fleet, EntityId from, EntityId to, DefinitionId good)
    {
        foreach (CartLine line in fleet.Lines)
        {
            if (line.Side == search.Side && line.EndFor(good) == to && line.OtherEnd(to) == from)
            {
                return line;
            }
        }

        return null;
    }

    /// <summary>Asks for the line's first Cart, or has one made when none is free for it.</summary>
    private static MatchOrder? MoreCarts(ReasonSearch search, CartFleet fleet, CartLine line)
    {
        if (line.Wanted == 0)
        {
            return MatchOrder.ForBuilding(MatchOrderKind.SetLineCarts, search.Side, line.Id, 1);
        }

        foreach ((EntityId id, CartYardState yard) in fleet.Yards)
        {
            if (yard.Wanted == 0 && search.BuildingAt(id) is BuildingState { IsUnderConstruction: false } building && building.Side == search.Side
                && fleet.CountOf(search.Side, search.Match.OwnerOfBuilding) < fleet.Rules.MaxPerSide)
            {
                return MatchOrder.ForBuilding(MatchOrderKind.SetCartQueue, search.Side, id, 1);
            }
        }

        return null;
    }

    /// <summary>What holds <paramref name="cart"/> up; null while it does what it should.</summary>
    private static Answer? TroubleOf(ReasonSearch search, CartFleet fleet, CartState cart)
    {
        if (cart is { IsHeldUp: true, IsBroken: false })
        {
            // It goes on in a moment, and the alert says who is at it.
            return null;
        }

        if (search.Match.IsGroundClosed(cart.Position))
        {
            return new Answer(WorkReasons.OfGround(search, EntityId.None, cart.Position), Weight: StandstillWeight.Passing);
        }

        if (search.Match.WaitsOutStorm(cart) || (!search.Match.IsStormOn && cart is { CanDrive: false, IsBroken: false } && search.Match.IsBellOn(search.Side)))
        {
            return new Answer(new ReasonStep(ReasonKind.WaitsOutStorm, EntityId.None) { Place = cart.Position }, Weight: StandstillWeight.Passing);
        }

        if (!cart.CanDrive)
        {
            return WhyStuck(search, cart, isInTheWay: false);
        }

        if (cart.HasNoWay)
        {
            return new Answer(new ReasonStep(ReasonKind.CartFindsNoRoad, EntityId.None) { Place = cart.Position });
        }

        if (cart.Waited > TickRate.TicksPerSecond && BatteryReasons.InTheWay(search, cart) is Answer robot)
        {
            return robot;
        }

        if (cart.Waited < (int)(fleet.Rules.JamSeconds * TickRate.TicksPerSecond))
        {
            return null;
        }

        CartState first = cart;
        for (int i = 0; i < LongestQueue && first.WaitsAt < 0 && SeenAhead(search, fleet, first) is CartState ahead; i++)
        {
            first = ahead;
        }

        return first.IsStuck ? WhyStuck(search, first, isInTheWay: true)
            : SeenAhead(search, fleet, first) is { IsStuck: true } blocker ? WhyStuck(search, blocker, isInTheWay: true)
            : first.WaitsAt >= 0 ? new Answer(NameOf(search, fleet.Roads.CenterOf(first.WaitsAt)))
            : null;
    }

    /// <summary>The Cart <paramref name="cart"/> stands behind, when its Side sees that one: a queue may lead on into the Fog of war.</summary>
    private static CartState? SeenAhead(ReasonSearch search, CartFleet fleet, CartState cart) =>
        fleet.Find(cart.Behind) is CartState ahead && search.Match.Fog.IsVisibleTo(search.Side, ahead.Id) ? ahead : null;

    /// <summary>A crossing has no name of its own: it is the one by the nearest building of the Side.</summary>
    private static ReasonStep NameOf(ReasonSearch search, Vector3 crossing)
    {
        EntityId nearest = EntityId.None;
        float closest = float.PositiveInfinity;
        foreach (BuildingState building in search.Match.Buildings)
        {
            float distance = Movement.UnitMover.FlatDistance(building.Position, crossing);
            if (building.Side == search.Side && building.IsAlive && distance < closest)
            {
                (nearest, closest) = (building.Id, distance);
            }
        }

        return new ReasonStep(ReasonKind.CrossingJammed, EntityId.None) { Other = nearest, Place = crossing };
    }

    private static Answer? WhyStuck(ReasonSearch search, CartState cart, bool isInTheWay)
    {
        // One of an enemy's has nothing to say about why it stands there.
        ReasonStep step = new(cart.IsBroken ? isInTheWay ? ReasonKind.CartInTheWay : ReasonKind.CartBroken : ReasonKind.CartWithoutPuller, EntityId.None) { Place = cart.Position };
        if (cart.Side != search.Side || cart is { IsHeldUp: true, IsBroken: false })
        {
            return new Answer(step with { Kind = ReasonKind.CartInTheWay });
        }

        if (cart.IsBroken)
        {
            return new Answer(step, Weight: search.Match.Fleet is not CartFleet fleet || search.Match.YardToMendAt(fleet, cart) == null ? StandstillWeight.Stuck : StandstillWeight.Mild);
        }

        if (!cart.Puller.IsNone)
        {
            return null;
        }

        EntityId worker = search.NearestIdle(cart.Position, ReasonSearch.IsWorker);
        return new Answer(step) { Helps = [worker.IsNone ? null : MatchOrder.ForUnits(MatchOrderKind.PullCart, search.Side, [worker], cart.Id)] };
    }
}
