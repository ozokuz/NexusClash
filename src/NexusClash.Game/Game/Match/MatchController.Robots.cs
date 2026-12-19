using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>
/// The Robot views of the simulation's match: nodes bound to its Robots by entity id, redrawn after
/// every tick, and the fog lookups the match still asks the game for (#21).
/// </summary>
public sealed partial class MatchController
{
    private readonly List<Robot> _robotViews = new();

    /// <summary>Binds <paramref name="robot"/> to a Robot the match adds for it where the node stands.</summary>
    internal void BindRobot(Robot robot)
    {
        if (_simulation == null || robot.IsBound || robot.IsRemoteView)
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
        if (_views.TryGetRobot(id, out _))
        {
            return;
        }

        ShowProducedRobot(factory, id);
    }

    private void ShowProducedRobot(EntityId factory, EntityId id)
    {
        RobotState state = _simulation!.GetRobot(id);
        Robot robot = SpawnRobotView(state);
        if (_fogOfWar != null && _fogOfWar.IsInitialized)
        {
            SideId local = LocalSide;
            robot.SetVisibleToPlayer(state.Side == local || _fogOfWar.IsFullMapRevealEnabled || _fogOfWar.IsEntityVisibleTo(local, robot));
        }

        if (_views.TryGetBuilding(factory, out Entities.Buildings.Building? view) && view.RobotFactory != null)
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
    }

    /// <summary>Every live, bound Robot view, in entity-id order.</summary>
    private List<Robot> CollectRobotViews()
    {
        _robotViews.Clear();
        foreach (SideState side in _sides.Values)
        {
            foreach (Robot robot in side.Robots)
            {
                if (robot != null && GodotObject.IsInstanceValid(robot) && robot.IsBound && !robot.IsRemoteView)
                {
                    _robotViews.Add(robot);
                }
            }
        }

        _robotViews.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        return _robotViews;
    }

    /// <summary>Remembers where each Robot is drawn before the tick, so frames can draw between the last two ticks.</summary>
    private void BeginRobotViewTick()
    {
        foreach (Robot robot in CollectRobotViews())
        {
            robot.Mover?.BeginTick();
        }
    }

    /// <summary>
    /// Redraws every Robot view from <see cref="LastView"/>: what the local viewer sees, so a Host
    /// draws exactly what a Guest or a Replay of the same Side would. A Robot the viewer cannot see
    /// stays where it was last seen; one the match no longer holds dies (or leaves, when the
    /// match skipped past the moment).
    /// </summary>
    private void SyncRobotViews()
    {
        foreach (Robot robot in CollectRobotViews())
        {
            if (_lastView != null && _lastView.TryGetRobot(robot.Id, out RobotView shown))
            {
                robot.DrawView(shown);
            }
            else if (_simulation!.TryGetRobot(robot.Id, out RobotState state) && state.IsAlive)
            {
                continue;
            }
            else if (EffectsSuppressed)
            {
                robot.SyncLeft();
            }
            else
            {
                robot.SyncRemoved();
            }
        }
    }

    private bool TryGetRobotView(EntityId id, out Robot robot)
    {
        bool found = _views.TryGetRobot(id, out Robot? view);
        robot = view!;
        return found;
    }
}
