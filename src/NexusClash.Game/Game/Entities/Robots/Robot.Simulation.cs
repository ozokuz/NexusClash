using Godot;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Entities.Robots;

/// <summary>
/// The Robot as a view of the simulation's <see cref="RobotState"/>: bound by entity id, it puts
/// its body where the last tick left the Robot and draws its HP. A pose set on the node from
/// outside (staging in tests, a Combat robot turning to fire) is handed to the match before the
/// match next reads it.
/// </summary>
public sealed partial class Robot
{
    private SimulationMatch? _simulation;
    private Vector3 _syncedPosition;
    private float _syncedYaw;
    private int _syncedEpoch = -1;

    /// <summary>The simulation's match this view draws, once bound.</summary>
    public SimulationMatch? Simulation => _simulation;

    public bool IsBound => _simulation != null;

    /// <summary>The Robot in the match; null when unbound or gone.</summary>
    public RobotState? SimulationState
    {
        get
        {
            if (_simulation == null || !_simulation.TryGetRobot(Id, out RobotState state))
            {
                return null;
            }

            return state;
        }
    }

    /// <summary>Makes this node the view of Robot <paramref name="id"/> of <paramref name="match"/>.</summary>
    internal void Bind(SimulationMatch match, EntityId id)
    {
        _simulation = match;
        SetId(id);
        if (match.TryGetRobot(id, out RobotState state))
        {
            SyncView(state);
            Mover?.ForgetPreviousTransform();
        }
    }

    /// <summary>
    /// Draws <paramref name="state"/>: the body where the Robot stands, facing its way, and its HP.
    /// A Robot the match killed without a hit on this node dies here.
    /// </summary>
    internal void SyncView(RobotState state)
    {
        if (!state.IsAlive)
        {
            ShowDestroyed();
            return;
        }

        Vector3 position = state.Position.ToGodot();
        if (IsInsideTree())
        {
            GlobalPosition = position;
        }
        else
        {
            Position = position;
        }

        Rotation = new Vector3(0f, state.Yaw, 0f);
        _syncedPosition = position;
        _syncedYaw = state.Yaw;
        if (_simulation != null && _syncedEpoch != _simulation.ViewEpoch)
        {
            _syncedEpoch = _simulation.ViewEpoch;
            Mover?.ForgetPreviousTransform();
        }

        SyncHp(state.Hp, state.MaxHp);
        _workerBehavior?.ObserveSync(state);
        _combatLogic?.ObserveSync();
    }

    /// <summary>Redraws this kept node after the match was restored to a keyframe.</summary>
    internal void RedrawAfterRestore(RobotState state)
    {
        _destructionNotified = false;
        SyncView(state);
        Mover?.ForgetPreviousTransform();
    }

    /// <summary>The match no longer holds this Robot: it dies here if it has not already.</summary>
    internal void SyncRemoved() => ShowDestroyed();

    /// <summary>Takes this view away without its death (the match it drew skipped past the moment).</summary>
    internal void SyncLeft()
    {
        MarkRemoved();
        NotifyDestroyedOnce();
        QueueFree();
    }

}
