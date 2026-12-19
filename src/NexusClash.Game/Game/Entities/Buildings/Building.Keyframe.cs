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
        buildingType,
        isUnderConstruction,
        constructionDuration,
        constructionElapsed,
        operationalSightRange,
        CaptureDeconstructKeyframe(),
        automaticFactory?.CaptureKeyframe(),
        robotFactory?.CaptureKeyframe(),
        turretBehavior?.CaptureKeyframe(match));

    /// <summary>
    /// Puts this building back to <paramref name="keyframe"/>. Its builders come back as each Worker
    /// is restored, so restore buildings first.
    /// </summary>
    internal void RestoreKeyframe(Keyframe keyframe, MatchController match)
    {
        RestoreEntityKeyframe(keyframe.Entity);
        isUnderConstruction = keyframe.IsUnderConstruction;
        constructionDuration = keyframe.ConstructionDuration;
        constructionElapsed = keyframe.ConstructionElapsed;
        operationalSightRange = keyframe.OperationalSightRange;
        RestoreDeconstructKeyframe(keyframe.Removal);
        destructionNotified = false;
        assignedBuilders.Clear();
        if (keyframe.AutomaticFactory != null)
        {
            automaticFactory?.RestoreKeyframe(keyframe.AutomaticFactory);
        }

        if (keyframe.RobotFactory != null)
        {
            robotFactory?.RestoreKeyframe(keyframe.RobotFactory);
        }

        if (keyframe.Turret != null)
        {
            turretBehavior?.RestoreKeyframe(keyframe.Turret, match);
        }

        ApplyVisualState();
        if (isUnderConstruction)
        {
            UpdateConstructionVisualProgress();
        }
    }
}
