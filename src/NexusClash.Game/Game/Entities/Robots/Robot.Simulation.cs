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
    private EntityId _id;
    private Vector3 _syncedPosition;
    private float _syncedYaw;
    private int _syncedEpoch = -1;

    /// <summary>The simulation's match this view draws, once bound.</summary>
    public SimulationMatch? Simulation => _simulation;

    /// <summary>The Robot's entity id in the match: its NetId.</summary>
    public EntityId Id => _id;

    public bool IsBound => _simulation != null;

    /// <summary>The Robot in the match, after taking any pose set on the node; null when unbound or gone.</summary>
    public RobotState? SimulationState
    {
        get
        {
            if (_simulation == null || !_simulation.TryGetRobot(_id, out RobotState state))
            {
                return null;
            }

            AdoptStagedPose(state);
            return state;
        }
    }

    /// <summary>Makes this node the view of Robot <paramref name="id"/> of <paramref name="match"/>; its NetId becomes the entity id.</summary>
    internal void Bind(SimulationMatch match, EntityId id)
    {
        _simulation = match;
        _id = id;
        SetNetId(id.Value);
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
            if (IsAlive)
            {
                ApplyDamage(0, CurrentHp);
            }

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

    /// <summary>The match no longer holds this Robot: it dies here if it has not already.</summary>
    internal void SyncRemoved()
    {
        if (IsAlive)
        {
            ApplyDamage(0, CurrentHp);
        }
    }

    /// <summary>Hands a pose set on the node since the last sync to the match (staging, or turning to fire).</summary>
    internal void AdoptStagedPose()
    {
        if (_simulation != null && _simulation.TryGetRobot(_id, out RobotState state))
        {
            AdoptStagedPose(state);
        }
    }

    private void AdoptStagedPose(RobotState state)
    {
        if (!state.IsAlive)
        {
            return;
        }

        Vector3 position = IsInsideTree() ? GlobalPosition : Position;
        float yaw = Rotation.Y;
        if (position == _syncedPosition && yaw == _syncedYaw)
        {
            return;
        }

        _simulation!.PlaceRobot(_id, position.ToNumerics(), yaw);
        _syncedPosition = position;
        _syncedYaw = yaw;
    }

    public override void TakeDamage(int amount)
    {
        if (_simulation == null || _isNetworkProxy)
        {
            base.TakeDamage(amount);
            return;
        }

        if (amount <= 0 || !IsAlive || !_simulation.TryGetRobot(_id, out RobotState state) || !state.IsAlive)
        {
            return;
        }

        _simulation.DamageRobot(_id, amount);
        ApplyDamage(state.Hp, amount);
    }

    public override int Heal(int amount)
    {
        if (_simulation == null || _isNetworkProxy)
        {
            return base.Heal(amount);
        }

        int healed = _simulation.HealRobot(_id, amount);
        if (_simulation.TryGetRobot(_id, out RobotState state))
        {
            SyncHp(state.Hp, state.MaxHp);
        }

        return healed;
    }
}
