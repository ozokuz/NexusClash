using Godot;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Match;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Entities.Units;

/// <summary>
/// The Unit as a view of the simulation's <see cref="UnitState"/>: bound by entity id, it puts
/// its body where the last tick left the Unit and draws its HP. A pose set on the node from
/// outside (staging in tests, a Combat unit turning to fire) is handed to the match before the
/// match next reads it.
/// </summary>
public sealed partial class Unit
{
    private SimulationMatch? _simulation;
    private int _syncedEpoch = -1;

    /// <summary>The simulation's match this view draws, once bound.</summary>
    public SimulationMatch? Simulation => _simulation;

    public bool IsBound => _simulation != null;

    /// <summary>
    /// The Unit in the match, for staging, tests and the match controller's own drawing only:
    /// everything that shows or decides something about the Unit reads <see cref="Shown"/>.
    /// </summary>
    public UnitState? SimulationState
    {
        get
        {
            if (_simulation == null || !_simulation.TryGetUnit(Id, out UnitState state))
            {
                return null;
            }

            return state;
        }
    }

    /// <summary>
    /// This Unit as the local viewer's <see cref="MatchController.LastView"/> shows it: on a Host,
    /// a Guest and in a Replay alike. Null with no view yet, outside a match, or when the view does
    /// not hold it (out of sight, or gone); its <see cref="UnitView.Detail"/> is null for another Team's Unit.
    /// </summary>
    public UnitView? Shown =>
        !Id.IsNone && MatchController.FindFor(this)?.LastView is MatchView view && view.TryGetUnit(Id, out UnitView shown) ? shown : null;

    /// <summary>What only the Unit's Team knows of it, as <see cref="Shown"/> holds it.</summary>
    public UnitDetail? ShownDetail => Shown?.Detail;

    /// <summary>Makes this node the view of Unit <paramref name="id"/> of <paramref name="match"/>.</summary>
    internal void Bind(SimulationMatch match, EntityId id)
    {
        _simulation = match;
        SetId(id);
        if (match.TryGetUnit(id, out UnitState state))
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
    /// Draws <paramref name="shown"/>, the Unit as the local viewer's <c>MatchView</c> shows it:
    /// the body where it stands, facing its way, and its HP. A Unit the viewer cannot see is not
    /// drawn here: it stays where it was last seen.
    /// </summary>
    internal void DrawView(UnitView shown)
    {
        DrawPose(shown.Position.ToGodot(), shown.Yaw);
        if (_simulation != null && _syncedEpoch != _simulation.ViewEpoch)
        {
            _syncedEpoch = _simulation.ViewEpoch;
            Mover?.ForgetPreviousTransform();
        }

        SyncHp(shown.Hp, shown.MaxHp);
        ShowConditions(shown.Conditions);
        ShowSizeAndFlight(shown);
        ShowLoad(shown.Load?.Good);
        if (shown.Detail?.Air is AirView air)
        {
            ShowAir(air);
        }
        else
        {
            ShowBattery(shown.Detail?.Battery);
        }

        _workerBehavior?.ObserveSync(shown.Side, shown.Detail);
        _combatLogic?.ObserveSync(shown.Detail);
    }

    /// <summary>Leaves a Unit that stands still alone, as moving a node moves all its parts.</summary>
    private void DrawPose(Vector3 position, float yaw)
    {
        if (!IsInsideTree())
        {
            Position = position;
        }
        else if (GlobalPosition != position)
        {
            GlobalPosition = position;
        }

        Vector3 rotation = new(0f, yaw, 0f);
        if (Rotation != rotation)
        {
            Rotation = rotation;
        }
    }

    /// <summary>
    /// Puts this kept node back where the match restored to a keyframe holds it; the next
    /// <see cref="DrawView"/> then draws what the viewer sees of it.
    /// </summary>
    internal void RedrawAfterRestore(UnitState state)
    {
        _destructionNotified = false;
        DrawPose(state.Position.ToGodot(), state.Yaw);
        SyncHp(state.Hp, state.MaxHp);
        Mover?.ForgetPreviousTransform();
    }

    /// <summary>The match no longer holds this Unit: it dies here if it has not already.</summary>
    internal void SyncRemoved() => ShowDestroyed();

    /// <summary>Takes this view away without its death (the match it drew skipped past the moment).</summary>
    internal void SyncLeft()
    {
        MarkRemoved();
        NotifyDestroyedOnce();
        QueueFree();
    }

}
