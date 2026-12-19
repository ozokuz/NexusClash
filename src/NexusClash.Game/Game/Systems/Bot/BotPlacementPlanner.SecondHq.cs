using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;

namespace NexusClash.Systems.Bot;

/// <summary>Where the Bot puts its second HQ: behind its starting HQ, away from the enemy it marches on.</summary>
internal sealed partial class BotPlacementPlanner
{
    /// <summary>
    /// Places a second HQ at least <see cref="BotTuningValues.SecondHqMinDistance"/> from
    /// <paramref name="ownHq"/>, in the half facing away from the nearest enemy HQ, so one raid can't
    /// reach both and the Side keeps a fallback. Spots a short walk from the starting HQ only.
    /// </summary>
    public bool TryPlaceSecondHq(SideId controlledSide, MatchController controller, SideState side, Building? ownHq)
    {
        if (ownHq == null || !GodotObject.IsInstanceValid(ownHq))
        {
            return false;
        }

        Vector3 hqPos = BotQueries.GetWorldPosition(ownHq);
        Building? enemyHq = BotQueries.FindNearestEnemyHq(controller, controlledSide);
        Vector3 away = enemyHq != null ? hqPos - BotQueries.GetWorldPosition(enemyHq) : hqPos;
        away.Y = 0f;
        float baseAngle = away.LengthSquared() > 0.01f ? Mathf.Atan2(away.Z, away.X) : 0f;

        BotTuningValues tuning = BotQueries.ResolveTuning(controller.Config);
        float[] radii = new float[Mathf.Max(1, tuning.SecondHqRingCount)];
        for (int i = 0; i < radii.Length; i++)
        {
            radii[i] = tuning.SecondHqMinDistance + (i * tuning.SecondHqRingStep);
        }

        // Straight back first, then out to either side, but never past side-on toward the enemy.
        int rearAngles = (RingAngleSteps / 2) + 1;
        return TryPlaceOnRings(controlledSide, controller, side, BuildingType.HQ, ownHq, baseAngle, radii, rearAngles);
    }
}
