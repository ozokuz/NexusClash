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
/// where he goes; when either of them lets go it lies there, and the other is done with it too.
/// </summary>
public sealed partial class Match
{
    /// <summary>How near one has to be to another Unit to do something about its battery, in metres from edge to edge.</summary>
    private const float ErrandReach = 0.6f;

    /// <summary>How many it takes to carry a flat Unit, and how far behind the first it hangs and the second walks, in metres.</summary>
    private const int Carriers = 2;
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
        && _unitsById.TryGetValue(errand.Robot, out UnitState? robot) && robot.Battery!.Carrier != unit.Id;

    /// <summary>How much slower <paramref name="unit"/> goes because of what it carries off.</summary>
    private float CarryPaceOf(UnitState unit) => _robotErrands.Count > 0 && RobotErrandOf(unit.Id) is { Home.IsNone: false } ? Mode.Batteries!.CarrySpeed : 1f;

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

        PutOnGround(unit);
        if (_unitsById.TryGetValue(errand.Robot, out UnitState? robot))
        {
            PutDown(robot);
        }
    }

    /// <summary>Nobody carries <paramref name="robot"/> any more; whoever is still at it picks it up again when there are two, or else is done with it.</summary>
    private void PutDown(UnitState robot)
    {
        robot.Battery!.Carrier = EntityId.None;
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

        if (!_unitsById.TryGetValue(errand.Robot, out UnitState? robot) || !robot.IsAlive || !StillApplies(errand.Kind, unit, robot))
        {
            EndRobotErrand(unit);
        }
        else if (!errand.Home.IsNone)
        {
            TickCarryingHome(unit, robot, errand);
        }
        else if (!IsAtRobot(unit, robot))
        {
            KeepWalkingToRobot(unit, robot);
        }
        else
        {
            unit.Mover.Stop(this);
            switch (errand.Kind)
            {
                case RobotErrandKind.Give:
                    GiveCharge(unit, unit.Battery!, robot, robot.Battery!);
                    EndRobotErrand(unit);
                    break;
                case RobotErrandKind.Push:
                    robot.Battery!.Pushed++;
                    break;
                default:
                    TryLift(unit, robot);
                    break;
            }
        }
    }

    private bool StillApplies(RobotErrandKind kind, UnitState unit, UnitState robot) => robot.Battery is BatteryState battery && kind switch
    {
        RobotErrandKind.Give => battery.Charge < battery.Full && battery.Carrier.IsNone && unit.Battery is BatteryState own && CanGive(own),
        RobotErrandKind.Push => battery is { IsFlat: true, IsAside: false, Carrier.IsNone: true } && IsOnRoad(robot),
        _ => battery.IsFlat && !AreAllies(unit.Side, robot.Side) && HasMate(unit, robot),
    };

    /// <summary>True while somebody else of its Side is still to carry <paramref name="robot"/> off with <paramref name="unit"/>. Who lost all charge on the way won't come.</summary>
    private bool HasMate(UnitState unit, UnitState robot) => _robotErrands.Exists(other => other.Unit != unit.Id && other.Kind == RobotErrandKind.Carry && other.Robot == robot.Id
        && _unitsById.TryGetValue(other.Unit, out UnitState? mate) && mate is { IsAlive: true, IsFlat: false } && mate.Side == unit.Side);

    private bool IsOnRoad(UnitState unit) => _roads is Roads.RoadNetwork roads && roads.At(unit.Position).Code != 0;

    /// <summary>True for one that has more than its gift over what makes it leave for a station itself.</summary>
    private bool CanGive(BatteryState battery) => battery.Charge > ShareOf(battery, Mode.Batteries!.LowPerMille + Mode.Batteries.GiftPerMille);

    private bool IsAtRobot(UnitState unit, UnitState robot) =>
        UnitMover.FlatDistance(unit.Position, robot.Position) <= RadiusOf(unit) + RadiusOf(robot) + ErrandReach;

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

    private void GiveCharge(UnitState unit, BatteryState from, UnitState robot, BatteryState to)
    {
        int gift = ShareOf(from, Mode.Batteries!.GiftPerMille);
        bool wasFlat = to.IsFlat;
        from.Charge -= gift;
        to.Charge += gift;
        if (wasFlat)
        {
            to.StandUp();
            to.Place = Vector3.Zero;
            PutOnGround(robot);
        }
    }

    /// <summary>Two are at a flat Unit of an enemy: they pick it up, and the first of them leads the way to the nearest HQ or Depot.</summary>
    private void TryLift(UnitState unit, UnitState robot)
    {
        int other = _robotErrands.FindIndex(errand => errand.Unit != unit.Id && errand is { Kind: RobotErrandKind.Carry, Home.IsNone: true } && errand.Robot == robot.Id
            && _unitsById.TryGetValue(errand.Unit, out UnitState? mate) && mate is { IsAlive: true, CanWork: true } && mate.Side == unit.Side && IsAtRobot(mate, robot));
        if (other < 0 || !robot.Battery!.Carrier.IsNone)
        {
            return;
        }

        if (!TryFindHomeFor(unit, out BuildingState? home))
        {
            EndRobotErrand(unit);
            return;
        }

        robot.Battery.Carrier = unit.Id;
        int own = _robotErrands.FindIndex(errand => errand.Unit == unit.Id);
        _robotErrands[own] = _robotErrands[own] with { Home = home.Id };
        _robotErrands[other] = _robotErrands[other] with { Home = home.Id };
        unit.RepathCooldown = 0f;
    }

    private bool TryFindHomeFor(UnitState unit, [NotNullWhen(true)] out BuildingState? home) => TryFindNearestStore(unit, id => _stores!.At(id)?.Depot != null, out home);

    private void TickCarryingHome(UnitState unit, UnitState robot, RobotErrand errand)
    {
        if (robot.Battery!.Carrier != unit.Id)
        {
            return;
        }

        bool isHelped = _robotErrands.Exists(other => other.Unit != unit.Id && other.Robot == robot.Id && !other.Home.IsNone
            && _unitsById.TryGetValue(other.Unit, out UnitState? mate) && mate is { IsAlive: true, CanWork: true });
        if (!isHelped || !_buildingsById.TryGetValue(errand.Home, out BuildingState? home) || !home.IsOperational)
        {
            PutDown(robot);
        }
        else if (IsAtBuilding(unit, home))
        {
            BringIn(robot, home);
        }
        else if (!TryKeepWalkingTo(unit, home))
        {
            EndRobotErrand(unit);
        }
    }

    /// <summary><paramref name="robot"/> is taken apart at <paramref name="home"/>: what it held falls there, and it leaves no wreck.</summary>
    private void BringIn(UnitState robot, BuildingState home)
    {
        PutDown(robot);
        robot.Battery!.Carrier = home.Id;
        DamageUnit(robot.Id, robot.Hp);
        Goods.Deposit(home.Side, new GoodsContext(home.Id, home.Position), Mode.Batteries!.Prize);
    }

    /// <summary>True for one that an enemy took apart: nothing of it is left where it died.</summary>
    private bool WasBroughtIn(UnitState unit) => unit.Battery is { Carrier.IsNone: false } battery && _buildingsById.ContainsKey(battery.Carrier);

    /// <summary>After everybody moved: what two carry off hangs between them.</summary>
    private void MoveCarried()
    {
        foreach (RobotErrand errand in _robotErrands)
        {
            if (errand.Home.IsNone || !_unitsById.TryGetValue(errand.Robot, out UnitState? robot) || !_unitsById.TryGetValue(robot.Battery!.Carrier, out UnitState? first))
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
            : !battery.IsFlat ? OrderRejection.NotFlat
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
        if (rejection == OrderRejection.None)
        {
            rejection = Mode.Batteries == null ? OrderRejection.HasNoBattery : ValidateErrand(issuer, kind, order.Target, out robot);
        }

        if (rejection == OrderRejection.None && kind == RobotErrandKind.Carry)
        {
            units.RemoveAll(unit => unit.Hero != null);
            rejection = units.Count < Carriers ? OrderRejection.NeedsTwoCarriers : TryFindHomeFor(units[0], out _) ? OrderRejection.None : OrderRejection.NotADepot;
        }

        if (robot == null || rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        // More than it takes would only stand about: the nearest go, and the others keep what they do.
        units.RemoveAll(unit => unit == robot);
        Vector3 at = robot.Position;
        units.Sort((a, b) => UnitMover.FlatDistance(a.Position, at) is float one && UnitMover.FlatDistance(b.Position, at) is float two && one != two ? one.CompareTo(two) : a.Id.CompareTo(b.Id));
        UnitTally tally = new(tag, order.Kind);
        RefuseWalls(units, tally);
        int wanted = kind == RobotErrandKind.Carry ? Carriers : 1;
        OrderRejection unfit = OrderRejection.None;
        foreach (UnitState unit in units)
        {
            if (wanted == 0)
            {
                break;
            }

            if (kind == RobotErrandKind.Give && (unit.Battery is not BatteryState battery || !CanGive(battery)))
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
