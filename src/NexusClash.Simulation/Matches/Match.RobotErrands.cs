using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What Units do about each other's batteries: one with charge gives a friend a little of it, anybody pushes a flat one off the road, and two
/// carry a flat one of an enemy home, where its Side gets something for it. The first of the two walks, and the flat one and the second go
/// where he goes; when either of them lets go it lies there, and the other is done with it too. Those who carry the wounded go on the same errands (Match.Wounded.cs).
/// </summary>
public sealed partial class Match
{
    /// <summary>How far behind the first of its carriers a flat Unit hangs and the second walks, in metres.</summary>
    private const float CarriedBehind = 0.6f;

    /// <summary>In entity-id order of the Units that go, each once.</summary>
    private readonly List<RobotErrand> _robotErrands = [];

    /// <summary>What <paramref name="unit"/> is to do about the battery of another; null without such an Order.</summary>
    internal RobotErrand? RobotErrandOf(EntityId unit)
    {
        foreach (RobotErrand errand in _robotErrands)
        {
            if (errand.Unit == unit)
            {
                return errand;
            }
        }

        return null;
    }

    /// <summary>True for the second of two who carry a flat Unit.</summary>
    private bool IsCarryingBehind(UnitState unit) => _robotErrands.Count > 0 && RobotErrandOf(unit.Id) is { Kind: RobotErrandKind.Carry, Home.IsNone: false } errand
        && _unitsById.TryGetValue(errand.Robot, out UnitState? robot) && robot.Battery is BatteryState battery && battery.Carrier != unit.Id;

    /// <summary>How much slower <paramref name="unit"/> goes because of what it carries off.</summary>
    private float CarryPaceOf(UnitState unit) => _robotErrands.Count > 0 && RobotErrandOf(unit.Id) is { Home.IsNone: false } errand
            ? (errand.Kind == RobotErrandKind.Fetch ? RescueOf(unit.Side)?.CarrySpeed : Mode.Batteries?.CarrySpeed) ?? 1f
        : _laboratoriesOnTheWay.Count > 0 && LaboratoryOf(unit.Id) is { } carried ? Definitions.GetBuilding(carried.Laboratory).Expedition!.CarrySpeed
        : 1f;

    private void SendOnErrand(UnitState unit, RobotErrandKind kind, UnitState robot)
    {
        ClearOrders(unit);
        unit.Queue.Clear();
        unit.Mover.Stop(this);
        unit.RepathCooldown = 0f;
        int before = _robotErrands.FindIndex(other => other.Unit.CompareTo(unit.Id) > 0);
        _robotErrands.Insert(before < 0 ? _robotErrands.Count : before, new RobotErrand(unit.Id, kind, robot.Id, EntityId.None));
    }

    /// <summary><paramref name="unit"/> has another Order, or died. A flat Unit it carried with somebody lies on the ground again.</summary>
    private void DropRobotErrand(UnitState unit)
    {
        if (_robotErrands.Count == 0 || RobotErrandOf(unit.Id) is not RobotErrand errand)
        {
            return;
        }

        _robotErrands.RemoveAll(other => other.Unit == unit.Id);
        if (errand.Home.IsNone)
        {
            return;
        }

        if (errand.Kind == RobotErrandKind.Fetch)
        {
            PutDownWounded(errand.Robot);
            return;
        }

        PutOnGround(unit);
        if (_unitsById.TryGetValue(errand.Robot, out UnitState? robot) && robot.Battery is BatteryState battery)
        {
            PutDown(robot, battery);
        }
    }

    /// <summary>Nobody carries <paramref name="robot"/> any more; whoever is still at it picks it up again when there are two, or else is done with it.</summary>
    private void PutDown(UnitState robot, BatteryState battery)
    {
        battery.Carrier = EntityId.None;
        PutOnGround(robot);
        for (int i = 0; i < _robotErrands.Count; i++)
        {
            if (_robotErrands[i] is { Home.IsNone: false } errand && errand.Robot == robot.Id && _unitsById.TryGetValue(errand.Unit, out UnitState? unit))
            {
                _robotErrands[i] = errand with { Home = EntityId.None };
                unit.Mover.Stop(this);
                PutOnGround(unit);
            }
        }
    }

    private void PutOnGround(UnitState unit)
    {
        if (TrySampleNavMesh(unit.Position, 3f, out Vector3 ground))
        {
            unit.Position = ground with { Y = GroundHeightAt(ground) };
        }
    }

    private void EndRobotErrand(UnitState unit)
    {
        DropRobotErrand(unit);
        unit.Mover.Stop(this);
    }

    /// <summary>One tick of a Unit that goes to another for its battery: it walks there and does what it came for.</summary>
    private void TickRobotErrand(UnitState unit)
    {
        if (_robotErrands.Count == 0 || RobotErrandOf(unit.Id) is not RobotErrand errand)
        {
            return;
        }

        if (errand.Kind == RobotErrandKind.Fetch)
        {
            TickFetching(unit, errand);
            return;
        }

        if (Mode.Batteries is not BatteriesRecord rules)
        {
            return;
        }

        if (!_unitsById.TryGetValue(errand.Robot, out UnitState? robot) || !robot.IsAlive || robot.Battery is not BatteryState battery || !StillApplies(errand.Kind, unit, robot, battery, rules))
        {
            EndRobotErrand(unit);
        }
        else if (!errand.Home.IsNone)
        {
            TickCarryingHome(unit, robot, battery, errand, rules);
        }
        else if (!IsAtRobot(unit, robot, rules))
        {
            KeepWalkingToRobot(unit, robot);
        }
        else
        {
            unit.Mover.Stop(this);
            switch (errand.Kind)
            {
                case RobotErrandKind.Give when unit.Battery is BatteryState own:
                    GiveCharge(own, robot, battery, rules);
                    EndRobotErrand(unit);
                    break;
                case RobotErrandKind.Push:
                    battery.Pushed++;
                    break;
                default:
                    TryLift(unit, robot, battery, rules);
                    break;
            }
        }
    }

    private bool StillApplies(RobotErrandKind kind, UnitState unit, UnitState robot, BatteryState battery, BatteriesRecord rules) => kind switch
    {
        RobotErrandKind.Give => battery.Charge < battery.Full && battery.Carrier.IsNone && unit.Battery is BatteryState own && CanGive(own, rules),
        RobotErrandKind.Push => robot.IsFlat && battery is { IsAside: false, Carrier.IsNone: true } && IsOnRoad(robot),
        _ => battery.IsFlat && !AreAllies(unit.Side, robot.Side) && HasMate(unit, robot),
    };

    /// <summary>True while somebody else of its Side is still to carry <paramref name="robot"/> off with <paramref name="unit"/>. Who lost all charge on the way won't come.</summary>
    private bool HasMate(UnitState unit, UnitState robot) => _robotErrands.Exists(other => other.Unit != unit.Id && other.Kind == RobotErrandKind.Carry && other.Robot == robot.Id
        && _unitsById.TryGetValue(other.Unit, out UnitState? mate) && mate is { IsAlive: true, IsFlat: false } && mate.Side == unit.Side);

    private bool IsOnRoad(UnitState unit) => _roads is Roads.RoadNetwork roads && roads.At(unit.Position).Code != 0;

    /// <summary>True for one that has more than its gift over what makes it leave for a station itself.</summary>
    private bool CanGive(BatteryState battery, BatteriesRecord rules) => battery.Charge > ShareOf(battery, rules.LowPerMille + rules.GiftPerMille);

    private bool IsAtRobot(UnitState unit, UnitState robot, BatteriesRecord rules) =>
        UnitMover.FlatDistance(unit.Position, robot.Position) <= RadiusOf(unit) + RadiusOf(robot) + rules.HelpReach;

    private void KeepWalkingToRobot(UnitState unit, UnitState robot)
    {
        // The other may walk on meanwhile.
        bool isOnTheWay = unit.Mover.IsMoving && UnitMover.FlatDistance(unit.Mover.Destination, robot.Position) < 1.5f;
        if (isOnTheWay || unit.RepathCooldown > 0f)
        {
            return;
        }

        unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
        if (!unit.Mover.TryMoveTo(this, robot.Position, RadiusOf(unit) + RadiusOf(robot) + 0.2f, 1.5f))
        {
            EndRobotErrand(unit);
        }
    }

    private void GiveCharge(BatteryState from, UnitState robot, BatteryState to, BatteriesRecord rules)
    {
        int gift = ShareOf(from, rules.GiftPerMille);
        bool wasFlat = to.IsFlat;
        from.Charge -= gift;
        to.Charge += gift;
        if (wasFlat)
        {
            to.StandUp();
            to.Place = null;
            PutOnGround(robot);
        }
    }

    /// <summary>Two are at a flat Unit of an enemy: they pick it up, and the first of them leads the way to the nearest HQ or Depot.</summary>
    private void TryLift(UnitState unit, UnitState robot, BatteryState battery, BatteriesRecord rules)
    {
        int other = _robotErrands.FindIndex(errand => errand.Unit != unit.Id && errand is { Kind: RobotErrandKind.Carry, Home.IsNone: true } && errand.Robot == robot.Id
            && _unitsById.TryGetValue(errand.Unit, out UnitState? mate) && mate is { IsAlive: true, CanWork: true } && mate.Side == unit.Side && IsAtRobot(mate, robot, rules));
        if (other < 0 || !battery.Carrier.IsNone)
        {
            return;
        }

        if (!TryFindHomeFor(unit, out BuildingState? home))
        {
            EndRobotErrand(unit);
            return;
        }

        battery.Carrier = unit.Id;
        int own = _robotErrands.FindIndex(errand => errand.Unit == unit.Id);
        _robotErrands[own] = _robotErrands[own] with { Home = home.Id };
        _robotErrands[other] = _robotErrands[other] with { Home = home.Id };
        unit.RepathCooldown = 0f;
    }

    private bool TryFindHomeFor(UnitState unit, [NotNullWhen(true)] out BuildingState? home)
    {
        home = null;
        return _stores is LocalStores stores && TryFindNearestStore(stores, unit, id => stores.At(id)?.Depot != null, out home);
    }

    private void TickCarryingHome(UnitState unit, UnitState robot, BatteryState battery, RobotErrand errand, BatteriesRecord rules)
    {
        if (battery.Carrier != unit.Id)
        {
            return;
        }

        bool isHelped = _robotErrands.Exists(other => other.Unit != unit.Id && other.Robot == robot.Id && !other.Home.IsNone
            && _unitsById.TryGetValue(other.Unit, out UnitState? mate) && mate is { IsAlive: true, CanWork: true });
        if (!isHelped || !_buildingsById.TryGetValue(errand.Home, out BuildingState? home) || !home.IsOperational)
        {
            PutDown(robot, battery);
        }
        else if (IsAtBuilding(unit, home))
        {
            BringIn(robot, battery, home, rules);
        }
        else if (!TryKeepWalkingTo(unit, home))
        {
            EndRobotErrand(unit);
        }
    }

    /// <summary><paramref name="robot"/> is taken apart at <paramref name="home"/>: what it held falls there, and it leaves no wreck.</summary>
    private void BringIn(UnitState robot, BatteryState battery, BuildingState home, BatteriesRecord rules)
    {
        PutDown(robot, battery);
        battery.Carrier = home.Id;
        DamageUnit(robot.Id, robot.Hp);
        Goods.Deposit(home.Side, new GoodsContext(home.Id, home.Position), rules.Prize);
    }

    /// <summary>True for one that an enemy took apart: nothing of it is left where it died.</summary>
    private bool WasBroughtIn(UnitState unit) => unit.Battery is { Carrier.IsNone: false } battery && _buildingsById.ContainsKey(battery.Carrier);

    /// <summary>After everybody moved: what two carry off hangs between them.</summary>
    private void MoveCarried()
    {
        foreach (RobotErrand errand in _robotErrands)
        {
            if (errand is { Kind: RobotErrandKind.Fetch, Home.IsNone: false })
            {
                MoveWounded(errand);
                continue;
            }

            if (errand.Home.IsNone || !_unitsById.TryGetValue(errand.Robot, out UnitState? robot) || robot.Battery is not BatteryState battery
                || !_unitsById.TryGetValue(battery.Carrier, out UnitState? first))
            {
                continue;
            }

            Vector3 back = new(-(float)SimMath.Sin(first.Yaw), 0f, -(float)SimMath.Cos(first.Yaw));
            UnitState moved = errand.Unit == first.Id ? robot : _unitsById[errand.Unit];
            Vector3 at = first.Position + (back * (errand.Unit == first.Id ? CarriedBehind : 2f * CarriedBehind));
            moved.Position = at with { Y = GroundHeightAt(at) };
            moved.Yaw = first.Yaw;
        }
    }

    /// <summary>What the Order's <see cref="MatchOrder.Target"/> can't be given, pushed or carried for; none when it can.</summary>
    private OrderRejection ValidateErrand(SideId issuer, RobotErrandKind kind, EntityId target, out UnitState? robot)
    {
        if (!_unitsById.TryGetValue(target, out robot) || !robot.IsAlive || !(AreAllies(issuer, robot.Side) || Fog.IsVisibleTo(issuer, target)))
        {
            return OrderRejection.TargetNotVisible;
        }

        return robot.Battery is not BatteryState battery ? OrderRejection.HasNoBattery
            : kind == RobotErrandKind.Give ? !AreAllies(issuer, robot.Side) ? OrderRejection.NotOwned : battery.Charge >= battery.Full ? OrderRejection.BatteryFull : OrderRejection.None
            : !(kind == RobotErrandKind.Push ? robot.IsFlat : battery.IsFlat) ? OrderRejection.NotFlat
            : kind == RobotErrandKind.Push ? battery.IsAside || !IsOnRoad(robot) ? OrderRejection.NotInTheWay : OrderRejection.None
            : AreAllies(issuer, robot.Side) ? OrderRejection.FriendlyTarget
            : OrderRejection.None;
    }

    private OrderOutcome SubmitRobotErrand(SideId issuer, MatchOrder order, OrderTag tag)
    {
        RobotErrandKind kind = order.Kind switch
        {
            MatchOrderKind.GiveCharge => RobotErrandKind.Give,
            MatchOrderKind.PushAside => RobotErrandKind.Push,
            _ => RobotErrandKind.Carry,
        };
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        UnitState? robot = null;
        BatteriesRecord? rules = Mode.Batteries;
        if (rejection == OrderRejection.None)
        {
            rejection = rules == null ? OrderRejection.HasNoBattery : ValidateErrand(issuer, kind, order.Target, out robot);
        }

        if (rejection == OrderRejection.None && rules != null && kind == RobotErrandKind.Carry)
        {
            units.RemoveAll(unit => unit.Hero != null);
            rejection = units.Count < rules.Carriers ? OrderRejection.NeedsTwoCarriers : TryFindHomeFor(units[0], out _) ? OrderRejection.None : OrderRejection.NotADepot;
        }

        if (robot == null || rules == null || rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        // More than it takes would only stand about: the nearest go, and the others keep what they do.
        units.RemoveAll(unit => unit == robot);
        Vector3 at = robot.Position;
        units.Sort((a, b) => UnitMover.FlatDistance(a.Position, at) is float one && UnitMover.FlatDistance(b.Position, at) is float two && one != two ? one.CompareTo(two) : a.Id.CompareTo(b.Id));
        UnitTally tally = new(tag, order.Kind);
        RefuseWalls(units, tally);
        int wanted = kind == RobotErrandKind.Carry ? rules.Carriers : 1;
        OrderRejection unfit = OrderRejection.None;
        foreach (UnitState unit in units)
        {
            if (wanted == 0)
            {
                break;
            }

            if (kind == RobotErrandKind.Give && (unit.Battery is not BatteryState battery || !CanGive(battery, rules)))
            {
                unfit = unit.Battery == null ? OrderRejection.HasNoBattery : OrderRejection.TooLittleCharge;
                continue;
            }

            SendOnErrand(unit, kind, robot);
            tally.Accept();
            wanted--;
        }

        if (wanted > 0 && unfit != OrderRejection.None)
        {
            tally.Refuse(unfit);
        }

        return tally.Outcome();
    }
}
