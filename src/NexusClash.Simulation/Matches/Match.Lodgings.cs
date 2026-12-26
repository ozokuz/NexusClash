using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Guests in a Storm (<see cref="LodgingState"/>). The Host keeps their places free from its yes on, so its own people can't take them, and
/// can't take them back once the Storm is on. Guests answer to the bell of their own Side. The Host's Team leaves them in peace on the way in,
/// inside, and for a while on the way home, and the pullers of Carts on a deal with it for as long as that runs.
/// </summary>
public sealed partial class Match
{
    /// <summary>Keeps the places <paramref name="terms"/> name, and returns the lodging; none for an offer without any.</summary>
    private EntityId BeginLodging(OfferBook book, SideId from, OfferTerms terms)
    {
        int given = OfferTerms.PlacesIn(terms.Gives);
        (SideId host, SideId guest) = given > 0 ? (from, terms.To) : (terms.To, from);
        int places = given + OfferTerms.PlacesIn(terms.Asks);
        if (places > 0 && FindRooms(host, guest, places) is List<(EntityId, int)> rooms)
        {
            LodgingState lodging = new(AllocateId(), host, guest, rooms);
            book.Lodgings.Add(lodging);
            return lodging.Id;
        }

        return EntityId.None;
    }

    /// <summary>Free places of <paramref name="host"/> for <paramref name="places"/> guests, those nearest to the HQ of <paramref name="guest"/> first; null when there are too few.</summary>
    private List<(EntityId Building, int Places)>? FindRooms(SideId host, SideId guest, int places)
    {
        System.Numerics.Vector3 home = HqPlaceOf(guest);
        List<(float Distance, BuildingState Building)> shelters = [];
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == host && building.IsAlive && FreeShelterIn(building, host) > 0)
            {
                shelters.Add((DistanceToEdge(building, home), building));
            }
        }

        shelters.Sort((a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Building.Id.CompareTo(b.Building.Id));
        List<(EntityId, int)> rooms = [];
        int left = places;
        foreach ((_, BuildingState building) in shelters)
        {
            int here = SimMath.Min(left, FreeShelterIn(building, host));
            if (here > 0)
            {
                rooms.Add((building.Id, here));
                left -= here;
            }
        }

        return left > 0 ? null : rooms;
    }

    /// <summary>How many places in <paramref name="building"/> are kept for guests of <paramref name="guest"/>.</summary>
    private int RoomsFor(SideId guest, EntityId building)
    {
        int places = 0;
        foreach (LodgingState lodging in _offers?.Lodgings ?? [])
        {
            places += !lodging.IsOver && lodging.Guest == guest ? lodging.PlacesIn(building) : 0;
        }

        return places;
    }

    /// <summary>True while <paramref name="building"/> has places that are kept for guests.</summary>
    internal bool HasRoomsForGuests(EntityId building) => _offers?.Lodgings.Exists(lodging => !lodging.IsOver && lodging.PlacesIn(building) > 0) == true;

    /// <summary>Its guests come out, or look for another place while their bell is on, and are left in peace for a while. Before the Storm the Goods for the places are off with it.</summary>
    /// <param name="isTold">True when it ends with those Goods, and both Sides hear and remember that as one deal.</param>
    private void EndLodging(LodgingState lodging, DealEnd end, SideId? by, bool isTold = false)
    {
        if (!IsStormOn && PaymentFor(_offers!, lodging) is DealState payment)
        {
            CallOff(_offers!, payment, end, by);
            return;
        }

        foreach (List<UnitState> units in new[] { new List<UnitState>(_unitsInside), new List<UnitState>(_units) })
        {
            foreach (UnitState unit in units)
            {
                if (unit.Side != lodging.Guest || !unit.IsAlive || unit.Refuge is not RefugeState refuge || refuge.Building.IsNone || lodging.PlacesIn(refuge.Building) == 0)
                {
                    continue;
                }

                // Whoever is only on the way there is among the people of the Host as well.
                lodging.Leaving.Remove(unit.Id);
                lodging.Leaving.Add(unit.Id);
                unit.Refuge = refuge with { Building = EntityId.None };
                if (_buildingsById.TryGetValue(unit.Inside, out BuildingState? building))
                {
                    LeaveBuilding(unit, building);
                }
            }
        }

        lodging.Until = _tick + (Mode.Offers!.WayHomeSeconds * TickRate.TicksPerSecond);
        foreach (SideId side in isTold ? [] : new[] { lodging.Host, lodging.Guest })
        {
            SideId other = lodging.OtherThan(side);
            _offers!.Of(side, other).Kept += end == DealEnd.Kept ? 1 : 0;
            _tickEvents.Add(new DealEnded(_tick, side, HqPlaceOf(side), lodging.Id, other, end, by));
        }
    }

    /// <summary>Its place in <paramref name="refuge"/> can't keep <paramref name="unit"/> any longer, whether it is there or on its way. A guest is still left in peace.</summary>
    private void LosePlace(UnitState unit, RefugeState refuge)
    {
        foreach (LodgingState lodging in _offers?.Lodgings ?? [])
        {
            if (lodging.Guest == unit.Side && !lodging.IsOver && lodging.PlacesIn(refuge.Building) > 0 && !lodging.Leaving.Contains(unit.Id))
            {
                lodging.Leaving.Add(unit.Id);
            }
        }

        unit.Refuge = refuge with { Building = EntityId.None };
    }

    /// <summary>The people of <paramref name="side"/> come out before the Storm is over: those who are guests are still left in peace.</summary>
    private void NoteGuestsLeave(SideId side)
    {
        foreach (LodgingState lodging in _offers?.Lodgings ?? [])
        {
            foreach (UnitState unit in lodging.Guest == side && !lodging.IsOver ? _unitsInside : [])
            {
                if (unit.Side == side && lodging.PlacesIn(unit.Inside) > 0 && !lodging.Leaving.Contains(unit.Id))
                {
                    lodging.Leaving.Add(unit.Id);
                }
            }
        }
    }

    /// <summary>Its own people come out of another Side's building before the Storm is over: those <paramref name="order"/> names, or all. They are left in peace on their way.</summary>
    private OrderOutcome CallGuestsOut(SideId guest, MatchOrder order, OrderTag tag)
    {
        UnitTally tally = new(tag, order.Kind);
        HashSet<EntityId> named = [.. order.Units];
        foreach (LodgingState lodging in _offers!.Lodgings)
        {
            foreach (UnitState unit in lodging.Guest == guest && !lodging.IsOver && lodging.PlacesIn(order.Target) > 0 ? UnitsInsideOf(order.Target) : [])
            {
                if (unit.Side == guest && (order.Units.Count == 0 || named.Remove(unit.Id)))
                {
                    lodging.Leaving.Remove(unit.Id);
                    lodging.Leaving.Add(unit.Id);
                    LeaveBuilding(unit, _buildingsById[order.Target]);
                    GoBackToWork(unit);
                    tally.Accept();
                }
            }
        }

        for (int i = 0; i < named.Count; i++)
        {
            tally.Refuse(OrderRejection.NotInCrew);
        }

        OrderOutcome outcome = tally.Outcome();
        return outcome.Accepted == 0 && outcome.Refused == 0 ? OrderOutcome.Refuse(tag, order.Kind, OrderRejection.NotInCrew) : outcome;
    }

    private void TickLodgings(OfferBook book)
    {
        for (int i = book.Lodgings.Count - 1; i >= 0; i--)
        {
            LodgingState lodging = book.Lodgings[i];
            lodging.Rooms.RemoveAll(room => !_buildingsById.TryGetValue(room.Building, out BuildingState? building) || building.Side != lodging.Host);
            if (!lodging.IsOver && (lodging.Rooms.Count == 0 || IsOutOfPlay(lodging.Guest)))
            {
                EndLodging(lodging, IsOutOfPlay(lodging.Guest) || IsOutOfPlay(lodging.Host) ? DealEnd.SideOut : DealEnd.PlaceLost, null);
            }

            if (lodging.IsOver && _tick >= lodging.Until)
            {
                book.Lodgings.RemoveAt(i);
            }
        }
    }

    /// <summary>The Storm is over: before everybody comes out, it is noted who were guests. Those with nothing else to do go home.</summary>
    private void EndLodgings()
    {
        foreach (LodgingState lodging in _offers?.Lodgings ?? [])
        {
            if (lodging.IsOver)
            {
                continue;
            }

            EndLodging(lodging, DealEnd.Kept, null);
            foreach (EntityId id in lodging.Leaving)
            {
                if (_unitsById.TryGetValue(id, out UnitState? unit) && unit.Refuge is { Work.Orders.Count: 0 } && _buildingsById.TryGetValue(StartingHqOf(unit.Side), out BuildingState? hq)
                    && TryPlanWalkTo(unit, hq, out System.Numerics.Vector3 point, out System.Numerics.Vector3[]? path))
                {
                    unit.Refuge = null;
                    WalkPlanned(unit, point, path);
                }
            }
        }
    }

    /// <summary><paramref name="id"/> hurt or robbed something of <paramref name="victim"/>: if it was on its way home from there, nobody leaves it in peace any more.</summary>
    private void ForfeitPassage(EntityId id, SideId victim)
    {
        foreach (LodgingState lodging in _offers?.Lodgings ?? [])
        {
            if (AreAllies(lodging.Host, victim))
            {
                lodging.Leaving.Remove(id);
            }
        }
    }

    private bool HasDealings => _offers is { } book && book.Deals.Count + book.Lodgings.Count > 0;

    /// <summary>The Side whose Team lets <paramref name="cart"/> through for the deal it drives for, also on its way home from it; null for none, and once one has robbed the other.</summary>
    private SideId? SafeWith(Carts.CartState cart) => cart.Line.IsNone || _offers?.DealOf(cart.Line) is not DealState deal || deal.End == DealEnd.Robbed ? null : deal.Host;

    /// <summary>
    /// True for whoever <paramref name="side"/> lets through as long as nobody tells its people otherwise: somebody who pulls a Cart on a deal with its
    /// Team, and its Team's guests. One who attacks its Team isn't. Gates open for it too (Match.Gates.cs).
    /// </summary>
    internal bool HasSafePassage(UnitState unit, SideId side)
    {
        if (!HasDealings || _offers is not OfferBook book || (unit.Weapon is WeaponState weapon && weapon.Target.IsLive && IsOnTeamOf(weapon.Target.Id, side)))
        {
            return false;
        }

        if (book.Deals.Count > 0 && _fleet!.CartOf(unit.Id) is Carts.CartState cart && SafeWith(cart) is SideId host && AreAllies(host, side))
        {
            return true;
        }

        foreach (LodgingState lodging in book.Lodgings)
        {
            if (lodging.Guest == unit.Side && AreAllies(lodging.Host, side)
                && (lodging.Leaving.Contains(unit.Id) || (!lodging.IsOver && unit.Refuge is RefugeState refuge && lodging.PlacesIn(refuge.Building) > 0)))
            {
                return true;
            }
        }

        return false;
    }
}
