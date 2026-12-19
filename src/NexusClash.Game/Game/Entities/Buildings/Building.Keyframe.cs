using NexusClash.Data;
using NexusClash.Entities.Buildings.Turret;
using NexusClash.Match;
using NexusClash.Systems.Production;
using RobotFactoryComponent = NexusClash.Entities.Buildings.RobotFactory.RobotFactory;

namespace NexusClash.Entities.Buildings;

public sealed partial class Building
{
    /// <summary>A building or Construction site in a keyframe (ADR 0009), with its factory or Turret.</summary>
    internal sealed record Keyframe(
        EntityKeyframe Entity,
        BuildingType Type,
        bool IsUnderConstruction,
        float ConstructionDuration,
        float ConstructionElapsed,
        float OperationalSightRange,
        DeconstructKeyframe Removal,
        AutomaticFactory.Keyframe? AutomaticFactory,
        RobotFactoryComponent.Keyframe? RobotFactory,
        TurretBehavior.Keyframe? Turret);

    internal Keyframe CaptureKeyframe(MatchController match) => new(
        CaptureEntityKeyframe(),
        _buildingType,
        _isUnderConstruction,
        _constructionDuration,
        _constructionElapsed,
        _operationalSightRange,
        CaptureDeconstructKeyframe(),
        _automaticFactory?.CaptureKeyframe(),
        _robotFactory?.CaptureKeyframe(),
        _turretBehavior?.CaptureKeyframe(match));

    /// <summary>
    /// Puts this building back to <paramref name="keyframe"/>. Its builders come back as each Worker
    /// is restored, so restore buildings first.
    /// </summary>
    internal void RestoreKeyframe(Keyframe keyframe, MatchController match)
    {
        RestoreEntityKeyframe(keyframe.Entity);
        _isUnderConstruction = keyframe.IsUnderConstruction;
        _constructionDuration = keyframe.ConstructionDuration;
        _constructionElapsed = keyframe.ConstructionElapsed;
        _operationalSightRange = keyframe.OperationalSightRange;
        RestoreDeconstructKeyframe(keyframe.Removal);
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

        ApplyVisualState();
        if (_isUnderConstruction)
        {
            UpdateConstructionVisualProgress();
        }
    }
}
