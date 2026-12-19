using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
using NexusClash.Systems.Orders;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>
/// The Robot views of the simulation's match: nodes bound to its Robots by entity id, redrawn after
/// every tick, and the Combat robot parts the match still asks the nodes for until #17.
/// </summary>
public sealed partial class MatchController : IInterimRobotParts
{
    private readonly List<Robot> _robotViews = new();

    /// <summary>Binds <paramref name="robot"/> to a Robot the match adds for it where the node stands.</summary>
    internal void BindRobot(Robot robot)
    {
        if (_simulation == null || robot.IsBound || robot.IsNetworkProxy)
        {
            return;
        }

        Vector3 position = robot.IsInsideTree() ? robot.GlobalPosition : robot.Position;
        EntityId id = _simulation.SpawnRobot(robot.Side, DefinitionIds.Of(robot.Type), position.ToNumerics(), robot.Rotation.Y);
        robot.Bind(_simulation, id);
    }

    /// <summary>A Robot Factory finished a Robot inside the tick: it gets its view now, and the factory's view hears of it.</summary>
    private void OnRobotProduced(EntityId factory, EntityId id)
    {
        RobotState state = _simulation!.GetRobot(id);
        RobotType type = DefinitionIds.RobotTypeOf(state.Definition);
        Node parent = _robotsContainer ?? (Node)this;
        Robot robot = ArenaBuilder.CreateRobotNode(state.Side, type, state.Position.ToGodot(), state.Yaw, _config, parent);
        robot.Name = $"{state.Side}_{type}_Net{id.Value}";
        KeepOnGround(robot);
        robot.Bind(_simulation, id);
        _netIds.SetRobot(id.Value, robot);
        GetSide(state.Side).RegisterRobot(robot);
        if (_fogOfWar != null && _fogOfWar.IsInitialized)
        {
            SideId local = LocalSide;
            robot.SetVisibleToPlayer(state.Side == local || _fogOfWar.IsFullMapRevealEnabled || _fogOfWar.IsEntityVisibleTo(local, robot));
        }

        if (_netIds.TryGetBuilding(factory.Value, out Entities.Buildings.Building? view) && view != null
            && GodotObject.IsInstanceValid(view) && view.RobotFactory != null)
        {
            view.RobotFactory.NotifyRobotSpawned(robot);
        }
    }

    /// <summary>Raises each Side's Robot cap change once a Robot build started or ended.</summary>
    internal void NotifyRobotCapChanges()
    {
        foreach (SideState side in _sides.Values)
        {
            side.NotifyIfReservationsMoved();
        }
    }

    /// <summary>A Robot view left the match outside its death (freed by a test, a restore): its Robot leaves the match too.</summary>
    private void RemoveRobotOf(Robot robot)
    {
        if (_simulation == null || !robot.IsBound || robot.Simulation != _simulation
            || !_simulation.TryGetRobot(robot.Id, out RobotState state) || !state.IsAlive)
        {
            return;
        }

        _simulation.DamageRobot(robot.Id, state.Hp);
        if (!_runningTick)
        {
            _simulation.ApplyRobotRemovals();
        }
    }

    /// <summary>Every live, bound Robot view, in entity-id order.</summary>
    private List<Robot> CollectRobotViews()
    {
        _robotViews.Clear();
        foreach (SideState side in _sides.Values)
        {
            foreach (Robot robot in side.Robots)
            {
                if (robot != null && GodotObject.IsInstanceValid(robot) && robot.IsBound && !robot.IsNetworkProxy)
                {
                    _robotViews.Add(robot);
                }
            }
        }

        _robotViews.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        return _robotViews;
    }

    /// <summary>Hands every pose set on a Robot node since the last redraw to the match.</summary>
    private void AdoptStagedRobotPoses()
    {
        foreach (Robot robot in CollectRobotViews())
        {
            robot.AdoptStagedPose();
        }
    }

    /// <summary>Remembers where each Robot is drawn before the tick, so frames can draw between the last two ticks.</summary>
    private void BeginRobotViewTick()
    {
        foreach (Robot robot in CollectRobotViews())
        {
            robot.AdoptStagedPose();
            robot.Mover?.BeginTick();
        }
    }

    /// <summary>Redraws every Robot view from the match.</summary>
    private void SyncRobotViews()
    {
        foreach (Robot robot in CollectRobotViews())
        {
            if (robot.Simulation!.TryGetRobot(robot.Id, out RobotState state))
            {
                robot.SyncView(state);
            }
            else
            {
                robot.SyncRemoved();
            }
        }
    }

    private bool TryGetRobotView(EntityId id, out Robot robot)
    {
        robot = null!;
        if (_netIds.TryGetRobot(id.Value, out Robot? view) && view != null && GodotObject.IsInstanceValid(view))
        {
            robot = view;
            return true;
        }

        return false;
    }

    void IInterimRobotParts.TickCombat(EntityId robot)
    {
        if (TryGetRobotView(robot, out Robot view) && view.Combat != null && view.IsInsideTree())
        {
            view.Combat.TickCombat(TickRate.TickSeconds, this);
        }
    }

    bool IInterimRobotParts.HasCombatOrder(EntityId robot) =>
        TryGetRobotView(robot, out Robot view) && view.Combat != null && view.Combat.State != CombatRobotState.Idle;

    bool IInterimRobotParts.IsCombatBusy(EntityId robot) =>
        TryGetRobotView(robot, out Robot view) && view.Combat != null
        && (view.Combat.State != CombatRobotState.Idle || view.Combat.IsAutoFiring(this));

    void IInterimRobotParts.CancelCombatOrders(EntityId robot)
    {
        if (TryGetRobotView(robot, out Robot view))
        {
            view.Combat?.CancelOrdersForMoveOrder();
        }
    }

    bool IInterimRobotParts.StartCombatOrder(EntityId robot, QueuedOrder order) =>
        TryGetRobotView(robot, out Robot view) && RobotCommandService.RunQueuedOrder(view, order, this, out _);

    void IInterimRobotParts.DealDamage(EntityId target, int amount)
    {
        if (_netIds.TryGetEntity(target.Value, out SideEntity? entity) && entity != null && GodotObject.IsInstanceValid(entity))
        {
            entity.TakeDamage(amount);
        }
    }

    public bool CanTarget(SideId side, EntityId target)
    {
        if (_fogOfWar == null || !_fogOfWar.IsInitialized)
        {
            return true;
        }

        return _netIds.TryGetEntity(target.Value, out SideEntity? entity) && _fogOfWar.CanSideTargetEntity(side, entity);
    }

    public bool IsDepositVisible(EntityId deposit) =>
        !_netIds.TryGetDeposit(deposit.Value, out Deposit? node) || node == null || !GodotObject.IsInstanceValid(node) || node.Visible;
}
