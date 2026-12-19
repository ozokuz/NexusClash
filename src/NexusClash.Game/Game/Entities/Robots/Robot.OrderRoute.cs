using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Simulation.Robots;
using NexusClash.World;
using NexusClash.Simulation.Orders;

namespace NexusClash.Entities.Robots;

public sealed partial class Robot
{
    private RobotOrderRoute _replicatedOrderRoute = RobotOrderRoute.None;

    /// <summary>
    /// Where this Robot's Orders lead now. A LAN Guest's proxy answers with what the Host last sent
    /// (<see cref="ApplyReplicatedOrderRoute"/>).
    /// </summary>
    public RobotOrderRoute DescribeOrderRoute()
    {
        if (_isNetworkProxy)
        {
            return _replicatedOrderRoute;
        }

        MoveToTarget? mover = Mover;
        Vector3? destination = mover != null && mover.IsMoving ? OnGround(mover.CurrentDestination) : null;
        List<OrderPoint> queued = new(OrderQueue.Count);
        var match = MatchController.FindFor(this);
        foreach (QueuedOrder order in OrderQueue.Entries)
        {
            SideEntity? target = null;
            if (!order.Target.IsNone && match != null)
            {
                match.TryGetEntityByNetId(order.Target.Value, out target);
            }

            Vector3 point = IsPlaced(target) ? target!.GlobalPosition : order.Point.ToGodot();
            queued.Add(new OrderPoint((MatchOrderKind)order.Kind, point));
        }

        return new RobotOrderRoute(DescribeCurrentOrder(), destination, queued);
    }

    /// <summary>On a LAN Guest: the route the Host sent for this Robot of the Guest's own Side.</summary>
    public void ApplyReplicatedOrderRoute(RobotOrderRoute route)
    {
        if (_isNetworkProxy)
        {
            _replicatedOrderRoute = route;
        }
    }

    /// <summary>The current Order's kind and point: its target, its Attack-move point, or where it walks.</summary>
    private OrderPoint? DescribeCurrentOrder()
    {
        SideEntity? target = null;
        MatchOrderKind kind = MatchOrderKind.Move;

        CombatRobotLogic? combat = Combat;
        if (combat != null)
        {
            switch (combat.State)
            {
                case CombatRobotState.AttackMoving:
                    return new OrderPoint(MatchOrderKind.AttackMove, OnGround(combat.AttackMovePoint));
                case CombatRobotState.Attacking:
                    target = combat.ExplicitTarget;
                    kind = MatchOrderKind.Attack;
                    break;
                case CombatRobotState.Rearming:
                case CombatRobotState.WaitingForAmmo:
                    target = combat.RearmFactory;
                    kind = MatchOrderKind.Rearm;
                    break;
            }
        }

        WorkerBehavior? worker = Worker;
        if (worker != null)
        {
            switch (worker.State)
            {
                case WorkerState.Attacking:
                    target = worker.AttackTarget;
                    kind = MatchOrderKind.Attack;
                    break;
                case WorkerState.MovingToConstructionSite:
                case WorkerState.Building:
                    target = worker.AssignedConstructionSite;
                    kind = MatchOrderKind.Build;
                    break;
                case WorkerState.MovingToDeposit:
                case WorkerState.Gathering:
                case WorkerState.MovingToStation:
                case WorkerState.Unloading:
                    target = worker.AssignedStation;
                    kind = MatchOrderKind.AssignWorker;
                    break;
            }
        }

        if (IsPlaced(target))
        {
            return new OrderPoint(kind, target!.GlobalPosition);
        }

        MoveToTarget? mover = Mover;
        if (mover != null && mover.IsMoving)
        {
            return new OrderPoint(kind, OnGround(mover.CurrentDestination));
        }

        return null;
    }

    /// <summary>Puts a point on the ground this Robot walks, not the navmesh's approximate height.</summary>
    private Vector3 OnGround(Vector3 point) =>
        Mover?.GroundHeight != null ? new Vector3(point.X, Mover.GroundHeight(point), point.Z) : point;

    private static bool IsPlaced(SideEntity? entity) =>
        entity != null && GodotObject.IsInstanceValid(entity) && entity.IsInsideTree();
}
