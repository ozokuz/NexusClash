using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Batteries in a Match mode that has them (<see cref="BatteriesRecord"/>): they empty with work, faster with a load, and more slowly while a
/// Unit stands about. A flat Unit drops its Orders and stands where it stopped, also on a road, where Carts wait behind it until it was pushed
/// aside. How it gets to a Charging Station before that is in Match.Charging.cs, and what others do with a flat one in Match.RobotErrands.cs.
/// </summary>
public sealed partial class Match
{
    /// <summary>The flat Units somebody pushed in this tick.</summary>
    private readonly HashSet<EntityId> _pushed = [];

    /// <summary>Leaves Unit <paramref name="id"/> so many thousandths of its battery: staging and tests. With 0 it goes flat in the next tick.</summary>
    public void SetBattery(EntityId id, int perMille)
    {
        if (_unitsById.TryGetValue(id, out UnitState? unit) && unit.Battery is BatteryState battery)
        {
            battery.Charge = SimMath.Max(1, (int)((long)battery.Full * perMille / 1000));
        }
    }

    /// <summary>What <paramref name="unit"/> uses this tick, in parts of its battery.</summary>
    private int DrainOf(UnitState unit, BatteryState battery, BatteriesRecord rules)
    {
        if (battery.Phase is ChargePhase.Charging || battery.IsOnPad || (battery.Phase == ChargePhase.Waiting && !unit.Mover.IsMoving))
        {
            return 0;
        }

        bool pulls = PullsNow(unit);
        bool moves = pulls || unit.Mover.IsMoving;
        if (!moves && (WaitsForRoom(unit) || (!unit.IsWorking && !HasCurrentOrder(unit))))
        {
            return battery.IdleDrain;
        }

        bool isLoaded = moves && (unit.Gathering is { HasCargo: true } || unit.Stolen != null || (pulls && _fleet?.CartOf(unit.Id) is { Load: not null }));
        return isLoaded ? battery.WorkDrain * rules.LoadFactor : battery.WorkDrain;
    }

    /// <summary>One tick of the battery of <paramref name="unit"/>, before it does anything.</summary>
    private void TickBattery(UnitState unit)
    {
        if (Mode.Batteries is not BatteriesRecord rules || unit.Battery is not BatteryState battery)
        {
            return;
        }

        if (!unit.IsFlat)
        {
            battery.Charge -= UsedAtPost(unit, DrainOf(unit, battery, rules));
            if (battery.IsFlat)
            {
                GoFlat(unit, battery);
            }
            else if (!unit.Served.IsNone && !battery.IsCharging && unit is { Refuge: null, Muster: null } && !IsAboutToCharge(unit))
            {
                ServeAgain(unit);
            }
        }
        else if (battery is { IsSliding: true, Place: Vector3 aside })
        {
            battery.Place = SlideTo(unit, aside, rules) ? null : aside;
        }
        else if (battery is { IsAside: false, Carrier.IsNone: true })
        {
            // Those who build there push it off the site.
            battery.Pushed += (_tick + unit.Id.Value) % CartLookTicks == 0 && StandsOnSite(unit) ? CartLookTicks : 0;
            if (battery.Pushed >= PushTicks(rules))
            {
                PushAside(unit, battery, rules);
            }
        }
    }

    private static int PushTicks(BatteriesRecord rules) => SimMath.Max(1, (int)(rules.PushSeconds * TickRate.TicksPerSecond));

    /// <summary><paramref name="unit"/> stops where it is and lets go of everything but what it holds. It goes on with its job once somebody gives it some charge.</summary>
    private void GoFlat(UnitState unit, BatteryState battery)
    {
        RememberJob(unit, comesBack: false);
        battery.Leave();
        battery.GoesOn = false;
        battery.Trouble = ChargeTrouble.None;
        NoteDeed(unit.Side, DeedKind.RunOutOfPower, what: unit.Id.Value);
        _tickEvents.Add(new RobotFlat(_tick, unit.Side, unit.Position, unit.Id));
    }

    /// <summary>
    /// Takes <paramref name="unit"/> away from what it does and puts that in front of its Order queue, which goes on by itself once the Unit is
    /// free again. With <paramref name="comesBack"/>, one that had nothing to do goes back to where it stands now.
    /// </summary>
    private void RememberJob(UnitState unit, bool comesBack)
    {
        EntityId served = ServedBy(unit);
        List<QueuedOrder> orders = [];
        if (unit.Battery is not { IsCharging: true } && unit.Air is not { IsAway: true } && unit.Refuge == null && ConvoyOf(unit).IsNone && JobOf(unit) is QueuedOrder job)
        {
            orders.Add(job);
        }

        orders.AddRange(unit.Refuge?.Work.Orders ?? unit.Ashore?.Work.Orders ?? unit.Queue.Entries);
        if (unit.Refuge != null && WeatherOf(unit.Side) is { IsBellOn: true } own && !own.WithoutPlace.Contains(unit.Id))
        {
            // The bell finds it a place again as soon as it can walk.
            own.WithoutPlace.Add(unit.Id);
        }

        if (comesBack && orders.Count == 0 && unit.Hurt == null && served.IsNone)
        {
            orders.Add(new QueuedOrder(UnitOrderKind.Move, unit.Position, EntityId.None, Definitions.Rules.MoveStoppingDistance));
        }

        ClearOrders(unit);
        unit.Queue.Restore(orders);
        unit.Mover.Stop(this);
        if ((Mode.Batteries != null && unit.Battery != null) || unit.Air != null)
        {
            // Only the ticks of its battery and its tank give it that back.
            unit.Served = served;
        }
    }

    /// <summary><see cref="CurrentOrderOf"/>, and what else a Unit with a battery can be at.</summary>
    private QueuedOrder? JobOf(UnitState unit)
    {
        float stopping = Definitions.Rules.MoveStoppingDistance;
        return _roads is Roads.RoadNetwork roads && RoadWorkOf(unit.Id) is int cell ? new QueuedOrder(UnitOrderKind.WorkOnRoads, roads.CenterOf(cell), EntityId.None, stopping)
            : unit.Weapon is { Order: CombatOrder.AttackMoving } weapon ? new QueuedOrder(UnitOrderKind.AttackMove, weapon.AttackMovePoint, EntityId.None, weapon.AttackMoveStoppingDistance)
            : IsPuller(unit.Id) ? null
            : CurrentOrderOf(unit);
    }

    /// <summary>Tells the traffic where flat Units lie on the road. One that was pushed aside once is in nobody's way any more, wherever it is.</summary>
    private void LookForFlatUnits(Carts.CartFleet fleet)
    {
        fleet.Traffic.ClearFlat();
        if (Mode.Batteries == null)
        {
            return;
        }

        foreach (UnitState unit in _units)
        {
            if (unit is { IsAlive: true, IsFlat: true, Battery: { IsAside: false, Carrier.IsNone: true } } && BuildGrid.TryCellAt(unit.Position, out int x, out int z))
            {
                fleet.Traffic.AddFlat(fleet.Roads.IndexOf(x, z), unit.Id);
            }
        }
    }

    /// <summary>Whoever pulls a Cart that can't drive on because of a flat Unit pushes that. Two Carts are no quicker than one.</summary>
    private void PushFlatUnits(Carts.CartFleet fleet)
    {
        if (Mode.Batteries == null)
        {
            return;
        }

        _pushed.Clear();
        foreach (Carts.CartState cart in fleet.Carts)
        {
            if (!cart.BehindRobot.IsNone && _pushed.Add(cart.BehindRobot) && _unitsById[cart.BehindRobot].Battery is BatteryState battery)
            {
                battery.Pushed++;
            }
        }
    }

    private bool StandsOnSite(UnitState unit)
    {
        foreach (BuildingState building in _buildings)
        {
            if (building is { IsAlive: true, IsUnderConstruction: true, IsSolid: true } && IsOnFootprint(unit, SiteArea.Of(building, 0f)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A flat <paramref name="unit"/> goes to the nearest free place off the road. Without one it stays, but blocks no road any more all the same.</summary>
    private void PushAside(UnitState unit, BatteryState battery, BatteriesRecord rules)
    {
        battery.IsAside = true;
        battery.Place = TryFindGroundOffRoad(unit, unit.Position, 1, rules.PushCells, out Vector3 place) ? place : null;
    }

    /// <summary>
    /// The middle of the nearest cell from <paramref name="nearest"/> to <paramref name="furthest"/> cells away from <paramref name="from"/> where
    /// <paramref name="unit"/> stands in nobody's way: free ground without a road, or a plan for one, and no other Unit there.
    /// </summary>
    private bool TryFindGroundOffRoad(UnitState unit, Vector3 from, int nearest, int furthest, out Vector3 place)
    {
        place = from;
        if (!BuildGrid.TryCellAt(from, out int x, out int z))
        {
            return false;
        }

        for (int ring = nearest; ring <= furthest; ring++)
        {
            float closest = float.PositiveInfinity;
            for (int dz = -ring; dz <= ring; dz++)
            {
                for (int dx = -ring; dx <= ring; dx += SimMath.Abs(dz) == ring ? 1 : 2 * ring)
                {
                    float distance = (dx * dx) + (dz * dz);
                    if (distance < closest && TryStandAt(unit, x + dx, z + dz, out Vector3 at))
                    {
                        (place, closest) = (at, distance);
                    }
                }
            }

            if (!float.IsPositiveInfinity(closest))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when <paramref name="unit"/> can stand in the cell for a while: ground it can walk on, off every road and out of the way of others.</summary>
    private bool TryStandAt(UnitState unit, int x, int z, out Vector3 place)
    {
        place = default;
        if (x < 0 || z < 0 || x >= BuildGrid.CellsX || z >= BuildGrid.CellsZ)
        {
            return false;
        }

        if (_roads is Roads.RoadNetwork roads && (roads.Codes[roads.IndexOf(x, z)] != 0 || roads.PlansOf(unit.Side).ContainsKey(roads.IndexOf(x, z))))
        {
            return false;
        }

        // In a crowd most cells are taken, and asking the navmesh is the dear part.
        Vector3 middle = BuildGrid.CellCenter(x, z);
        foreach (UnitState other in _units)
        {
            if (other != unit && other.IsAlive
                && (UnitMover.FlatDistance(other.Position, middle) < 0.8f || (other.Battery is { Phase: ChargePhase.Waiting, Place: Vector3 taken } && UnitMover.FlatDistance(taken, middle) < 0.8f)))
            {
                return false;
            }
        }

        return TrySampleNavMesh(middle with { Y = GroundHeightAt(middle) }, 0.2f, out place);
    }

    /// <summary>Moves <paramref name="unit"/> straight to <paramref name="place"/>, over whatever is there; true once it is there.</summary>
    private bool SlideTo(UnitState unit, Vector3 place, BatteriesRecord rules)
    {
        Vector3 way = place - unit.Position;
        way.Y = 0f;
        float step = rules.SlideSpeed * TickRate.TickSeconds;
        float left = SimMath.LengthSquared(way);
        if (left == 0f)
        {
            return true;
        }

        Vector3 next = left <= step * step ? place : unit.Position + (SimMath.Normalize(way) * step);
        unit.Position = next with { Y = GroundHeightAt(next) };
        return left <= step * step;
    }

    /// <summary>True for a Unit that charges or goes to, gets air, does something about another's battery, carries a laboratory or was hired away: it neither fights nor counts as idle.</summary>
    internal bool IsAwayForItself(UnitState unit) => IsCarryingLaboratory(unit) || unit.Air is { IsAway: true } || unit.Battery is { IsCharging: true } || (_robotErrands.Count > 0 && RobotErrandOf(unit.Id) != null) || IsHiredAway(unit.Id);

    /// <summary>True for a Unit that something else moves, or that stands inside a building on a pad: avoidance knows nothing of it.</summary>
    private bool IsOffItsFeet(UnitState unit) => IsHarnessed(unit) || IsSecondCarrier(unit)
        || (Mode.Batteries != null && (unit.Battery is { IsOnPad: true } or { Carrier.IsNone: false } or { IsSliding: true } || IsCarryingBehind(unit)));

    /// <summary>What Units keep about their batteries, in entity-id order, then who gives charge, pushes and carries. Nothing at all in a mode without batteries.</summary>
    private void WalkBatteries(IStateWalker walker)
    {
        if (walker.IsReading)
        {
            foreach (UnitState unit in EveryUnit())
            {
                // Whether it has one follows from what it is, in any mode.
                unit.Battery = unit.Side != SideId.Neutral && Definitions.GetUnit(unit.Definition).Battery is BatteryRecord record ? new BatteryState(record) : null;
            }
        }

        if (Mode.Batteries == null)
        {
            return;
        }

        foreach (UnitState unit in EveryUnit())
        {
            if (unit.Battery is BatteryState battery)
            {
                battery.Walk(walker);
                unit.WalkServed(walker);
            }
        }

        WalkList(walker, _robotErrands, errand => RobotErrand.Walk(walker, errand));
    }
}
