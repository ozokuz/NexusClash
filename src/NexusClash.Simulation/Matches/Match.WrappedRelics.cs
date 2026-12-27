using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Relics that a rival wraps up where they sit (<see cref="RelicRecord.WrapSeconds"/>): one doesn't work until somebody of its owner looks at it, or it comes to another place. Nobody tells the owner, so its own view says nothing about it.
/// </summary>
public sealed partial class Match
{
    private OrderOutcome SubmitWrapRelic(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        int index = _burdens.FindIndex(burden => burden.Id == order.Target);
        UnitState? worker = null;
        GoodAmount? price = null;
        BuildingState? home = null;
        if (rejection == OrderRejection.None)
        {
            if (index < 0 || GladeRules!.Survey != null || !_burdens[index].IsThere || !KnowsOfBurden(issuer, _burdens[index]) || RelicOf(_burdens[index]) is not { WrapSeconds: > 0 } relic)
            {
                rejection = OrderRejection.InvalidOrder;
            }
            else
            {
                GladeBurden burden = _burdens[index];
                bool isOwn = AreAllies(HostOf(burden), issuer);
                worker = units.Where(CanWorkAtGlade).MinBy(unit => (Vector3.DistanceSquared(unit.Position, burden.Position), unit.Id.Value));
                price = isOwn ? null : relic.WrapPrice;
                home = price == null ? null : HomeOf(issuer, burden.Position);
                NavFootprint ground = GroundOf(burden);
                rejection = !isOwn && (burden.LiftAt > 0 || (burden.WrappedBy is not SideId.Neutral and var by && AreAllies(by, issuer))) ? OrderRejection.BurdenTaken
                    : worker == null ? OrderRejection.CannotWorkAtGlade
                    : price is GoodAmount cloth && (home == null || Goods.Available(issuer, AtBuilding(home), cloth.Good) < cloth.Amount) ? OrderRejection.NotEnoughGoods
                    : !TryFindInteractionPoint(worker, ground.Center, ground.Size, InteractionReachOf(worker), out _, out _) ? OrderRejection.DestinationUnreachable
                    : OrderRejection.None;
            }
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        if (price is GoodAmount used)
        {
            Goods.TryCharge(issuer, AtBuilding(home!), used.Good, used.Amount);
        }

        ClearOrders(worker!);
        worker!.Queue.Clear();
        SetBurden(_burdens[index].LeftAlone() with { Carrier = worker.Id, IsBeingWrapped = true });
        return new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1);
    }

    /// <summary>One tick of <paramref name="unit"/>, which stands at <paramref name="burden"/>: a rival wraps it up for a while, and one of its own Side sees at once what is round it.</summary>
    private void Wrap(UnitState unit, GladeBurden burden)
    {
        if (AreAllies(HostOf(burden), unit.Side))
        {
            SetBurden(burden.LeftAlone() with { WrappedBy = SideId.Neutral });
        }
        else if (burden.LiftAt == 0)
        {
            SetBurden(burden with { LiftAt = _tick + TicksOf(RelicOf(burden)!.WrapSeconds) });
        }
        else if (_tick >= burden.LiftAt)
        {
            SetBurden(burden.LeftAlone() with { WrappedBy = unit.Side });
        }
    }

    /// <summary>True when <paramref name="side"/>, or whoever sees everything when that is null, knows that <paramref name="burden"/> is wrapped up: only who did it.</summary>
    internal bool KnowsOfWrap(SideId? side, GladeBurden burden) => burden.WrappedBy != SideId.Neutral && (side is not SideId asker || AreAllies(asker, burden.WrappedBy));

    /// <summary>True when somebody is on the way to fetch <paramref name="burden"/>, as far as <paramref name="side"/> can tell: only that one's own Team knows.</summary>
    internal bool IsFetchedFor(SideId? side, GladeBurden burden) => burden is { IsHeld: false, IsBeingWrapped: false, Carrier.IsNone: false } && _unitsById.TryGetValue(burden.Carrier, out UnitState? hand) && (side is not SideId asker || AreAllies(asker, hand.Side));

    /// <summary>True when somebody takes <paramref name="burden"/> out of a building as far as <paramref name="side"/> can tell: its owner doesn't see that one only wraps it up.</summary>
    internal bool IsBeingStolenFor(SideId? side, GladeBurden burden) => burden.LiftAt > 0 && !(burden.IsBeingWrapped && side is SideId asker && _unitsById.TryGetValue(burden.Carrier, out UnitState? unit) && !AreAllies(asker, unit.Side));
}
