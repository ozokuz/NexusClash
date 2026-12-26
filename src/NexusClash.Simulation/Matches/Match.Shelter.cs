using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Getting out of a Storm. The bell sends everyone who isn't in a crew to the nearest free place in a building with a
/// <see cref="ShelterRecord"/>, or in the HQ; a crew is safe where it works. Whoever is inside for it is one of the <see cref="UnitsInside"/> with a
/// <see cref="RefugeState"/>. An Order to one of them calls it out, and once it is done with that it comes back in while the bell is on. After
/// the all-clear everyone takes up again what they did.
/// </summary>
public sealed partial class Match
{
    /// <summary>How often the bell looks for places for those it found none for, in ticks.</summary>
    private const int ShelterLookTicks = 15;

    /// <summary>How many people <paramref name="building"/> keeps safe in a Storm besides its crew; 0 where there is no Weather cycle.</summary>
    internal int ShelterPlacesOf(BuildingState building) =>
        _weather == null || building.Side == SideId.Neutral ? 0 : PlacesUpstairs(building) + (building.KnowHow.HasCellar ? building.KnowHow.CellarPlaces : 0);

    private int PlacesUpstairs(BuildingState building) =>
        Definitions.GetBuilding(building.Definition) is { Shelter: ShelterRecord shelter } ? (building.Works.IsBigger ? SimMath.Max(shelter.Places, shelter.BiggerPlaces) : shelter.Places)
        : HomeUpgradeOf(building) is { ShelterPlaces: > 0 } home ? home.ShelterPlaces
        : IsHq(building) ? Mode.Weather!.HqPlaces
        : 0;

    /// <summary>
    /// How many more people of <paramref name="side"/> could go into <paramref name="building"/> now: nobody into one that is closed, burning down or not
    /// finished. Places kept for guests are free for those alone, and a guest finds no others.
    /// </summary>
    internal int FreeShelterIn(BuildingState building, SideId side)
    {
        int places = ShelterPlacesOf(building);
        if (places == 0 || !building.IsOperational || building.IsClosedToUnits)
        {
            return 0;
        }

        bool isGuest = building.Side != side;
        int kept = 0;
        foreach (SideId other in _offers is { Lodgings.Count: > 0 } ? _sides : [])
        {
            if (RoomsFor(other, building.Id) is > 0 and int rooms && (!isGuest || other == side))
            {
                kept += SimMath.Max(0, rooms - CountShelteredIn(building.Id, other));
            }
        }

        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                places -= unit.IsAlive && unit.Refuge is RefugeState refuge && refuge.Building == building.Id ? 1 : 0;
            }
        }

        return SimMath.Max(0, isGuest ? SimMath.Min(places, kept) : places - kept);
    }

    internal int CountShelteredIn(EntityId building, SideId side)
    {
        int count = 0;
        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                count += unit.Side == side && unit.IsAlive && unit.Refuge?.Building == building ? 1 : 0;
            }
        }

        return count;
    }

    /// <summary>The buildings the people of <paramref name="side"/> may shelter in, in entity-id order: its own, and those of others with places kept for them.</summary>
    internal IEnumerable<BuildingState> SheltersFor(SideId side)
    {
        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive && (building.Side == side || RoomsFor(side, building.Id) > 0) && ShelterPlacesOf(building) > 0)
            {
                yield return building;
            }
        }
    }

    /// <summary>True for somebody the bell sent inside, there already or on the way.</summary>
    internal bool IsSheltering(EntityId unit) =>
        (_unitsById.TryGetValue(unit, out UnitState? outside) ? outside : _unitsInside.Find(inside => inside.Id == unit)) is { Refuge: not null };

    /// <summary>How many of <paramref name="side"/>'s people are in a building because of the bell.</summary>
    internal int CountSheltered(SideId side)
    {
        int count = 0;
        foreach (UnitState unit in _unitsInside)
        {
            count += unit.Side == side && unit.IsAlive && unit.Refuge != null ? 1 : 0;
        }

        return count;
    }

    internal bool IsBellOn(SideId side) => WeatherOf(side) is { IsBellOn: true };

    private OrderOutcome SubmitBell(SideId side, MatchOrder order, OrderTag tag)
    {
        SideWeather? own = WeatherOf(side);
        bool rings = order.Kind == MatchOrderKind.RingBell;
        OrderRejection rejection = own == null || (rings && PhaseFor(side) == WeatherPhase.Calm) ? OrderRejection.NoStormComes
            : own.IsBellOn == rings ? (rings ? OrderRejection.BellIsOn : OrderRejection.BellIsOff)
            : OrderRejection.None;
        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection);
        }

        if (rings)
        {
            RingBell(side, own!);
        }
        else
        {
            SoundAllClear(side, own!, isStormOver: false);
        }

        return new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1);
    }

    private OrderOutcome SubmitTakeShelter(SideId side, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(side, order, out List<UnitState> units);
        BuildingState? building = null;
        if (rejection == OrderRejection.None)
        {
            rejection = RoomsFor(side, order.Target) > 0 && _buildingsById.TryGetValue(order.Target, out building) && building.IsAlive
                ? OrderRejection.None
                : ValidateOwnBuilding(side, order.Target, out building);
        }

        if (rejection == OrderRejection.None)
        {
            rejection = PhaseFor(side) == WeatherPhase.Calm ? OrderRejection.NoStormComes
                : ShelterPlacesOf(building!) == 0 ? OrderRejection.NoShelter
                : OrderRejection.None;
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        SortByDistance(units, building!);
        int free = FreeShelterIn(building!, side);
        UnitTally tally = new(tag, order.Kind);
        RefuseWalls(units, tally);
        foreach (UnitState unit in units)
        {
            bool hasPlace = unit.Refuge?.Building == building!.Id;
            OrderRejection result = !hasPlace && free <= 0 ? OrderRejection.ShelterFull
                : TrySendInside(unit, building) ? OrderRejection.None
                : OrderRejection.TargetUnreachable;
            free -= result == OrderRejection.None && !hasPlace ? 1 : 0;
            tally.Add(result);
        }

        return tally.Outcome();
    }

    private void RingBell(SideId side, SideWeather own)
    {
        own.IsBellOn = true;
        List<UnitState> called = [];
        foreach (UnitState unit in _units)
        {
            if (unit.Side == side && unit.Meal is { Crew.IsNone: false } trip)
            {
                EndMealTrip(unit, trip);
            }

            // Whoever is on the way to a crew or to a bed has a place there.
            if (unit.Side == side && unit.IsAlive && unit.Crewing.IsNone && !IsOnWayToBed(unit) && MindsStorm(unit))
            {
                called.Add(unit);
            }
        }

        own.Staying.Clear();
        // Nobody stays behind where that could cost them their place.
        if (MoodStepOf(side) is { LastCallSeconds: > 0 } && SheltersFor(side).Sum(building => FreeShelterIn(building, side)) >= called.Count)
        {
            own.Staying.AddRange(called.Where(unit => !IsUnitIdle(unit.Id)).Select(unit => unit.Id));
            called.RemoveAll(unit => own.Staying.Contains(unit.Id));
        }

        SendInside(side, called, own);
        _tickEvents.Add(new BellRung(_tick, side, HqPlaceOf(side)));
    }

    /// <summary>Gives <paramref name="units"/> the free places, the shortest way first, and notes who gets none.</summary>
    private void SendInside(SideId side, List<UnitState> units, SideWeather own)
    {
        List<(BuildingState Building, int Free)> shelters = [];
        foreach (BuildingState building in SheltersFor(side))
        {
            if (FreeShelterIn(building, side) is > 0 and int free)
            {
                shelters.Add((building, free));
            }
        }

        List<(float Distance, UnitState Unit, int Shelter)> ways = [];
        foreach (UnitState unit in units)
        {
            for (int i = 0; i < shelters.Count; i++)
            {
                ways.Add((DistanceToEdge(shelters[i].Building, unit.Position), unit, i));
            }
        }

        ways.Sort((a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance)
            : a.Unit != b.Unit ? a.Unit.Id.CompareTo(b.Unit.Id)
            : a.Shelter.CompareTo(b.Shelter));
        HashSet<EntityId> sent = [];
        foreach ((_, UnitState unit, int shelter) in ways)
        {
            if (shelters[shelter].Free > 0 && !unit.IsFlat && !sent.Contains(unit.Id) && TrySendInside(unit, shelters[shelter].Building))
            {
                shelters[shelter] = shelters[shelter] with { Free = shelters[shelter].Free - 1 };
                sent.Add(unit.Id);
            }
        }

        foreach (UnitState unit in units)
        {
            own.WithoutPlace.Remove(unit.Id);
            if (!sent.Contains(unit.Id) && unit.Refuge == null)
            {
                own.WithoutPlace.Add(unit.Id);
            }
        }
    }

    private bool TrySendInside(UnitState unit, BuildingState building)
    {
        // A partner's gate opens only for who has a place there, so it has that before the way is looked for.
        RefugeState refuge = unit.Refuge ?? unit.Hurt?.Work ?? RememberWork(unit);
        (RefugeState? hadRefuge, EntityId hadBuilding) = (unit.Refuge, refuge.Building);
        refuge.Building = building.Id;
        unit.Refuge = refuge;
        if (!TryPlanWalkTo(unit, building, out Vector3 point, out Vector3[]? path))
        {
            refuge.Building = hadBuilding;
            unit.Refuge = hadRefuge;
            return false;
        }

        ClearOrders(unit);
        unit.Queue.Clear();
        refuge.Building = building.Id;
        unit.Refuge = refuge;
        WalkPlanned(unit, point, path);
        return true;
    }

    /// <summary>What <paramref name="unit"/> does now, for <see cref="GoBackToWork"/>. To haul for a Depot and to pull a Cart are no Orders, so that is remembered apart.</summary>
    private RefugeState RememberWork(UnitState unit)
    {
        List<QueuedOrder> orders = [];
        if (CurrentOrderOf(unit) is QueuedOrder current)
        {
            orders.Add(current);
        }

        orders.AddRange(unit.Queue.Entries);
        return new RefugeState(orders, unit.Builder?.RepairHpPerSecond ?? 0f) { Served = ServedBy(unit) };
    }

    /// <summary>The Cart <paramref name="unit"/> pulls or the HQ or Depot it hauls for, also when it left that only to charge or for air; none when it does neither.</summary>
    private EntityId ServedBy(UnitState unit) => _fleet?.CartOf(unit.Id) is Carts.CartState cart ? cart.Id
        : IsHauler(unit.Id) ? _stores!.DepotOfHauler(unit.Id)
        : unit.Refuge?.Served ?? unit.Battery?.Served ?? unit.Air?.Served ?? EntityId.None;

    /// <summary>
    /// <paramref name="unit"/> pulls the Cart or hauls for the Depot <paramref name="served"/> again, unless others do by now. Both look for people of
    /// their own as well, but a Depot only close by, and a Cart takes whoever is nearest: a Shelter or a Charging Station far off would leave an HQ without haulers.
    /// </summary>
    private void Serve(UnitState unit, EntityId served)
    {
        if (!IsUnitIdle(unit.Id) || !CanPull(unit))
        {
            return;
        }

        if (_fleet is Carts.CartFleet fleet && fleet.Find(served) is Carts.CartState { Puller.IsNone: true } cart && NeedsPuller(fleet, cart))
        {
            Harness(fleet, cart, unit);
        }
        else if (_stores?.At(served) is { Depot: not null } depot && depot.Side == unit.Side && _stores.HaulersOf(served).Count < depot.Haulers)
        {
            _stores.SetHauler(unit.Id, served);
        }
    }

    /// <summary>One tick of a Unit the bell called that isn't inside yet.</summary>
    private void TickRefuge(UnitState unit, RefugeState refuge)
    {
        if (refuge.Building.IsNone)
        {
            return;
        }

        if (!_buildingsById.TryGetValue(refuge.Building, out BuildingState? building) || !building.IsOperational || building.IsClosedToUnits
            || (!IsAtBuilding(unit, building) && !TryKeepWalkingTo(unit, building)))
        {
            // Its place is gone: the bell finds it another one.
            refuge.Building = EntityId.None;
            unit.Mover.Stop(this);
            return;
        }

        if (IsAtBuilding(unit, building))
        {
            EnterBuilding(unit, building);
        }
    }

    /// <summary>Now and then, lets those out whose building can't shelter them any more, and finds places for them, and while the bell is on for whoever else has none.</summary>
    private void TickShelters(WeatherState weather)
    {
        if (_tick % ShelterLookTicks != 0)
        {
            return;
        }

        foreach (UnitState unit in new List<UnitState>(_unitsInside))
        {
            if (unit is { IsAlive: true, Refuge: RefugeState refuge } && _buildingsById.TryGetValue(unit.Inside, out BuildingState? building) && !building.IsOperational)
            {
                refuge.Building = EntityId.None;
                LeaveBuilding(unit, building);
            }
        }

        foreach (SideId side in _sides)
        {
            // Whoever was sent in without the bell and lost its place gets another one too.
            SideWeather own = weather.Sides[(int)side];
            List<UnitState> waiting = [];
            foreach (UnitState unit in _units)
            {
                if (unit.Side == side && unit.IsAlive && unit.Air is not { IsAway: true } && !IsOnWayToBed(unit) && MindsStorm(unit)
                    && (unit.Refuge is { Building.IsNone: true } || (own.IsBellOn && (own.WithoutPlace.Contains(unit.Id) || IsUnitIdle(unit.Id)))))
                {
                    waiting.Add(unit);
                }
            }

            waiting.AddRange(LastCalled(side, own).Where(unit => !waiting.Contains(unit)));
            if (waiting.Count > 0)
            {
                SendInside(side, waiting, own);
            }
        }
    }

    /// <summary>Those of <paramref name="side"/> who went on with their work after the bell and have to go now to be inside before the Storm. They stay no longer.</summary>
    private List<UnitState> LastCalled(SideId side, SideWeather own)
    {
        List<UnitState> called = [];
        if (own.Staying.Count == 0)
        {
            return called;
        }

        int spare = MoodStepOf(side)?.LastCallSeconds ?? 0;
        List<BuildingState> shelters = [.. SheltersFor(side).Where(building => FreeShelterIn(building, side) > 0)];
        for (int i = own.Staying.Count - 1; i >= 0; i--)
        {
            if (!_unitsById.TryGetValue(own.Staying[i], out UnitState? unit) || !unit.Crewing.IsNone || unit.Refuge != null)
            {
                own.Staying.RemoveAt(i);
                continue;
            }

            float distance = shelters.Count == 0 ? 0f : shelters.Min(building => DistanceToEdge(building, unit.Position));
            if (SecondsToStorm <= spare + (Mode.Weather!.DetourFactor * distance / Definitions.GetUnit(unit.Definition).Speed))
            {
                own.Staying.RemoveAt(i);
                called.Add(unit);
            }
        }

        return called;
    }

    /// <summary>The bell is off: everyone comes out and goes back to what they did, but for those under a hatch that opens only when the Storm is over. The hurt stay behind where there are beds for them.</summary>
    private void SoundAllClear(SideId side, SideWeather own, bool isStormOver)
    {
        own.IsBellOn = false;
        own.WithoutPlace.Clear();
        own.Staying.Clear();
        NoteGuestsLeave(side);
        foreach (UnitState unit in new List<UnitState>(_unitsInside))
        {
            if (unit.Side == side && unit.IsAlive && unit.Refuge != null && (isStormOver || !IsShutIn(unit)))
            {
                if (unit.Hurt is HurtState hurt && HasBedFor(unit, _buildingsById[unit.Inside]))
                {
                    (hurt.Work, hurt.Bed, unit.Refuge) = (unit.Refuge, unit.Inside, null);
                    continue;
                }

                LeaveBuilding(unit, _buildingsById[unit.Inside]);
            }
        }

        foreach (UnitState unit in _units)
        {
            if (unit.Side == side)
            {
                GoBackToWork(unit);
            }
        }
    }

    /// <summary>Its Order queue starts what <paramref name="unit"/> did before the bell, and skips what no longer applies.</summary>
    private void GoBackToWork(UnitState unit)
    {
        if (unit.Refuge is not RefugeState refuge)
        {
            return;
        }

        List<QueuedOrder> orders = [.. refuge.Orders];
        ClearOrders(unit);
        unit.Mover.Stop(this);
        if (unit.Hurt is HurtState hurt)
        {
            // It rests first.
            hurt.Work = refuge;
            return;
        }

        if (refuge.RepairHpPerSecond > 0f && orders.Count > 0)
        {
            Build(unit.Id, orders[0].Target, refuge.RepairHpPerSecond);
            orders.RemoveAt(0);
        }

        unit.Queue.Restore(orders);
        Serve(unit, refuge.Served);
    }

    /// <summary>
    /// Applies <paramref name="order"/> after calling out those it names who went in from the Storm: a player may send them anywhere. Whoever has
    /// nothing to do by it goes straight back in.
    /// </summary>
    private OrderOutcome ApplyToThoseInside(SideId side, MatchOrder order, OrderTag tag)
    {
        order = order is { Kind: MatchOrderKind.EmptyCatcher, Units.Count: 0 } ? WithNearestHand(side, order) : order;
        if (order.Units.Count == 0 || order.Kind == MatchOrderKind.ReleaseCrew || (Mode.Hurt == null && WeatherOf(side) == null))
        {
            return ValidateAndApply(side, order, tag);
        }

        if (order.Units.All(id => _unitsInside.Find(unit => unit.Id == id) is UnitState inside && inside.Side == side && IsShutIn(inside)))
        {
            return OrderOutcome.Refuse(tag, order.Kind, OrderRejection.HatchShut, order.Units.Count);
        }

        List<(UnitState Unit, RefugeState? Refuge, EntityId Building)> called = [];
        foreach (EntityId id in order.Units)
        {
            if (_unitsInside.Find(unit => unit.Id == id) is { IsAlive: true } inside && inside.Side == side && !IsOfCrew(inside) && !IsShutIn(inside))
            {
                called.Add((inside, inside.Refuge, inside.Inside));
                LeaveBuilding(inside, _buildingsById[inside.Inside]);
                inside.Refuge = null;
                if (inside.Hurt is HurtState patient)
                {
                    patient.Bed = EntityId.None;
                }
            }
        }

        OrderOutcome outcome = ValidateAndApply(side, order, tag);
        if (outcome.Applied)
        {
            WeatherOf(side)?.WithoutPlace.RemoveAll(id => order.Units.Contains(id));
        }

        foreach ((UnitState unit, RefugeState? refuge, EntityId was) in called)
        {
            if (unit.IsAlive && unit.Queue.Count == 0 && !HasCurrentOrder(unit) && _buildingsById.TryGetValue(was, out BuildingState? building))
            {
                EnterBuilding(unit, building);
                unit.Refuge = refuge;
                if (refuge == null)
                {
                    unit.Hurt!.Bed = was;
                }
            }
            else if (unit.Refuge is RefugeState next && refuge != null)
            {
                // It only changes places, and still knows what it did before the first one.
                refuge.Building = next.Building;
                unit.Refuge = refuge;
            }
        }

        ForgetWorkOfTheHurt(order, outcome);
        return outcome;
    }

    /// <summary><paramref name="building"/> can't keep the people in it any longer because of a hit: in a Storm or its Omen everyone hears of that, and who did it.</summary>
    private void NoteShelterBroken(BuildingState building, SideId? by)
    {
        if (by is SideId breaker && _weather is { Phase: not WeatherPhase.Calm } && UnitsInsideOf(building.Id).Exists(unit => unit.Refuge != null))
        {
            _tickEvents.Add(new ShelterBroken(_tick, building.Side, building.Position, building.Id, breaker));
        }
    }
}
