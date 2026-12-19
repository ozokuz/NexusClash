using Godot;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Views;
using NexusClash.Match;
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

    /// <summary>
    /// The Robot in the match, for staging, tests and the match controller's own drawing only:
    /// everything that shows or decides something about the Robot reads <see cref="Shown"/>.
    /// </summary>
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

    /// <summary>
    /// This Robot as the local viewer's <see cref="MatchController.LastView"/> shows it: on a Host,
    /// a Guest and in a Replay alike. Null with no view yet, outside a match, or when the view does
    /// not hold it (out of sight, or gone); its <see cref="RobotView.Detail"/> is null for another Team's Robot.
    /// </summary>
    public RobotView? Shown =>
        !Id.IsNone && MatchController.FindFor(this)?.LastView is MatchView view && view.TryGetRobot(Id, out RobotView shown) ? shown : null;

    /// <summary>What only the Robot's Team knows of it, as <see cref="Shown"/> holds it.</summary>
    public RobotDetail? ShownDetail => Shown?.Detail;

    /// <summary>Makes this node the view of Robot <paramref name="id"/> of <paramref name="match"/>.</summary>
    internal void Bind(SimulationMatch match, EntityId id)
    {
        _simulation = match;
        SetId(id);
        if (match.TryGetRobot(id, out RobotState state))
        {
            if (state.IsAlive)
            {
                DrawPose(state.Position.ToGodot(), state.Yaw);
                SyncHp(state.Hp, state.MaxHp);
            }

            Mover?.ForgetPreviousTransform();
        }
    }

    /// <summary>
    /// Draws <paramref name="shown"/>, the Robot as the local viewer's <c>MatchView</c> shows it:
    /// the body where it stands, facing its way, and its HP. A Robot the viewer cannot see is not
    /// drawn here: it stays where it was last seen.
    /// </summary>
    internal void DrawView(RobotView shown)
    {
        DrawPose(shown.Position.ToGodot(), shown.Yaw);
        if (_simulation != null && _syncedEpoch != _simulation.ViewEpoch)
        {
            _syncedEpoch = _simulation.ViewEpoch;
            Mover?.ForgetPreviousTransform();
        }

        SyncHp(shown.Hp, shown.MaxHp);
        _workerBehavior?.ObserveSync(shown.Side, shown.Detail);
        _combatLogic?.ObserveSync();
    }

    /// <summary>Draws this Robot where staging just put it, seen or not: staging sets the scene up, it does not look at it.</summary>
    internal void DrawStaged()
    {
        if (SimulationState is RobotState state && state.IsAlive)
        {
            DrawPose(state.Position.ToGodot(), state.Yaw);
            Mover?.ForgetPreviousTransform();
        }
    }

    private void DrawPose(Vector3 position, float yaw)
    {
        if (IsInsideTree())
        {
            GlobalPosition = position;
        }
        else
        {
            Position = position;
        }

        Rotation = new Vector3(0f, yaw, 0f);
        _syncedPosition = position;
        _syncedYaw = yaw;
    }

    /// <summary>
    /// Puts this kept node back where the match restored to a keyframe holds it; the next
    /// <see cref="DrawView"/> then draws what the viewer sees of it.
    /// </summary>
    internal void RedrawAfterRestore(RobotState state)
    {
        _destructionNotified = false;
        DrawPose(state.Position.ToGodot(), state.Yaw);
        SyncHp(state.Hp, state.MaxHp);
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
