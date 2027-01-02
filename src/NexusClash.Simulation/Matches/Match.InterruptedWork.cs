using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Work that something takes a Unit away from for a while. The bell, a bed and a Walkout keep it apart (<see cref="InterruptedWork"/>) until they are over. One that charges,
/// goes for air or lies flat keeps its Orders in its queue (<see cref="RememberJob"/>), and a break for a meal or a Kit interrupts none (Match.NeedTrips.cs).
/// </summary>
public sealed partial class Match
{
    /// <summary>What <paramref name="unit"/> does now, for <see cref="TakeUp"/>. To haul for a Depot, to pull a Cart and to walk along with a convoy are no Orders, so that is remembered apart.</summary>
    private InterruptedWork RememberWork(UnitState unit)
    {
        if (unit.Ashore is { } ashore)
        {
            return ashore.Work;
        }

        List<QueuedOrder> orders = [];
        if (ConvoyOf(unit).IsNone && CurrentOrderOf(unit) is QueuedOrder current)
        {
            orders.Add(current);
        }

        orders.AddRange(unit.Queue.Entries);
        return new InterruptedWork(orders, ServedBy(unit), unit.Builder?.RepairHpPerSecond ?? 0f);
    }

    /// <summary><paramref name="unit"/> puts down what it does and comes out if it is in a crew or a bed, for <see cref="TakeUp"/> to give it all that back.</summary>
    private InterruptedWork CallOut(UnitState unit)
    {
        if (unit.NeedTrip is { Crew.IsNone: false } trip)
        {
            EndNeedTrip(unit, trip); // It is out of its crew only to eat.
        }

        InterruptedWork work;
        if (unit.Hurt is { } hurt && (unit.IsPatient || hurt.Work != null))
        {
            // The building it lies in is not where it works.
            work = hurt.Work ?? new InterruptedWork([]);
            hurt.Work = null;
            if (_buildingsById.TryGetValue(unit.Inside, out BuildingState? bed))
            {
                LeaveBuilding(unit, bed);
            }
        }
        else if (_buildingsById.TryGetValue(unit.Inside, out BuildingState? building))
        {
            work = new InterruptedWork([new QueuedOrder(UnitOrderKind.Crew, building.Position, building.Id, ResolveMoveStoppingDistance(-1f))]);
            LeaveBuilding(unit, building);
        }
        else
        {
            work = RememberWork(unit);
        }

        ClearOrders(unit);
        unit.Queue.Clear();
        unit.Mover.Stop(this);
        return work;
    }

    /// <summary>The Line whose convoy <paramref name="unit"/> walks along with; none for any other. Its way to the Carts is no Order of its player's.</summary>
    private EntityId ConvoyOf(UnitState unit) => _fleet?.Escorts.GetValueOrDefault(unit.Id) ?? EntityId.None;

    /// <summary>The Cart <paramref name="unit"/> pulls, the convoy it walks along with or the HQ or Depot it hauls for, also when it left that only to charge, for air or for a wheel; none when it does neither.</summary>
    private EntityId ServedBy(UnitState unit) => _fleet?.CartOf(unit.Id) is CartState cart ? cart.Id
        : ConvoyOf(unit) is { IsNone: false } convoy ? convoy
        : IsHauler(unit.Id) ? _stores!.DepotOfHauler(unit.Id)
        : _wheelJobs.Find(job => job.Unit == unit.Id) is { Served.IsNone: false } wheel ? wheel.Served
        : unit.Refuge?.Work.Served ?? unit.Ashore?.Work.Served ?? unit.Served;

    /// <summary>
    /// <paramref name="unit"/> pulls the Cart, walks along with the convoy or hauls for the Depot <paramref name="served"/> again, unless others do by now. Both look for people of
    /// their own as well, but a Depot only close by, and a Cart takes whoever is nearest: a Shelter or a Charging Station far off would leave an HQ without haulers.
    /// One that has to charge first does it afterwards.
    /// </summary>
    private void Serve(UnitState unit, EntityId served)
    {
        if (IsAboutToCharge(unit))
        {
            unit.Served = served;
            return;
        }

        if (!IsUnitIdle(unit.Id))
        {
            return;
        }

        if (_fleet?.LineOf(served) is CartLine { IsConvoy: true } line && line.Side == unit.Side)
        {
            _fleet.SetEscort(unit.Id, line.Id);
            return;
        }

        if (!CanPull(unit))
        {
            return;
        }

        if (_fleet is CartFleet fleet && fleet.Find(served) is CartState { Puller.IsNone: true } cart && NeedsPuller(fleet, cart))
        {
            Harness(fleet, cart, unit);
        }
        else if (_stores?.At(served) is { Depot: not null } depot && depot.Side == unit.Side && _stores.HaulersOf(served).Count < depot.Haulers)
        {
            _stores.SetHauler(unit.Id, served);
        }
    }

    /// <summary><paramref name="unit"/> hauls or pulls again what it left to charge or for air.</summary>
    private void ServeAgain(UnitState unit)
    {
        EntityId served = unit.Served;
        unit.Served = EntityId.None;
        Serve(unit, served);
    }

    /// <summary><paramref name="unit"/> drops what it does now for <paramref name="work"/>. Its Order queue starts the Orders in turn and skips what no longer applies. A repair isn't a queued Order: a Hero called it.</summary>
    private void TakeUp(UnitState unit, InterruptedWork work)
    {
        ClearOrders(unit);
        unit.Mover.Stop(this);
        List<QueuedOrder> orders = [.. work.Orders];
        if (work.RepairHpPerSecond > 0f && orders.Count > 0)
        {
            Build(unit.Id, orders[0].Target, work.RepairHpPerSecond);
            orders.RemoveAt(0);
        }

        unit.Queue.Restore(orders);
        Serve(unit, work.Served);
    }
}
