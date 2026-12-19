using NexusClash.Data;
using NexusClash.Entities.Buildings.Turret;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Systems.Production;
using RobotFactoryComponent = NexusClash.Entities.Buildings.RobotFactory.RobotFactory;

namespace NexusClash.Entities.Buildings;

public sealed partial class Building
{
    /// <summary>
    /// A building's node in a keyframe (ADR 0009): what the view shows and the parts it still runs
    /// (factory or Turret). The simulation's match keyframes the building itself.
    /// </summary>
    internal sealed record Keyframe(
        EntityKeyframe Entity,
        BuildingType Type,
        float OperationalSightRange,
        AutomaticFactory.Keyframe? AutomaticFactory,
        RobotFactoryComponent.Keyframe? RobotFactory,
        TurretBehavior.Keyframe? Turret);

    internal Keyframe CaptureKeyframe(MatchController match) => new(
        CaptureEntityKeyframe(),
        _buildingType,
        _operationalSightRange,
        _automaticFactory?.CaptureKeyframe(),
        _robotFactory?.CaptureKeyframe(),
        _turretBehavior?.CaptureKeyframe(match));

    /// <summary>
    /// Puts this view back to <paramref name="keyframe"/> and redraws it from its restored building.
    /// Its builders are the match's; Workers re-assign as each is restored, so restore buildings first.
    /// </summary>
    internal void RestoreKeyframe(Keyframe keyframe, MatchController match)
    {
        RestoreEntityKeyframe(keyframe.Entity);
        _operationalSightRange = keyframe.OperationalSightRange;
        _destructionNotified = false;
        _assignedBuilders.Clear();
        if (keyframe.AutomaticFactory != null)
        {
            _automaticFactory?.RestoreKeyframe(keyframe.AutomaticFactory);
        }

        if (keyframe.RobotFactory != null)
        {
            _robotFactory?.RestoreKeyframe(keyframe.RobotFactory);
        }

        if (keyframe.Turret != null)
        {
            _turretBehavior?.RestoreKeyframe(keyframe.Turret, match);
        }

        if (BoundState is BuildingState state)
        {
            // Flip the drawn flag so the sync below always redraws sight and visuals for the restored state.
            _isUnderConstruction = !state.IsUnderConstruction;
            SyncView(state, raiseEvents: false);
        }

        ApplyVisualState();
        if (_isUnderConstruction)
        {
            UpdateConstructionVisualProgress();
        }
    }
}
