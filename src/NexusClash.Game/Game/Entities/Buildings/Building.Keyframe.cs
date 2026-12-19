using NexusClash.Data;
using NexusClash.Entities.Buildings.Turret;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;

namespace NexusClash.Entities.Buildings;

public sealed partial class Building
{
    /// <summary>
    /// A building's node in a keyframe (ADR 0009): what the view shows and the part it still runs
    /// (Turret). The simulation's match keyframes the building and its factory production.
    /// </summary>
    internal sealed record Keyframe(
        EntityKeyframe Entity,
        BuildingType Type,
        float OperationalSightRange,
        TurretBehavior.Keyframe? Turret);

    internal Keyframe CaptureKeyframe(MatchController match) => new(
        CaptureEntityKeyframe(),
        _buildingType,
        _operationalSightRange,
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
