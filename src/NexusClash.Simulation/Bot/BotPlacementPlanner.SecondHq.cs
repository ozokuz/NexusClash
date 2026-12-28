using System;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Bot;

/// <summary>Where the Bot puts its second HQ: behind its starting HQ, away from the enemy it marches on.</summary>
internal sealed partial class BotPlacementPlanner
{
    /// <summary>
    /// Places <paramref name="hq"/> as a second HQ at least the tuning's second-HQ distance from <paramref name="ownHq"/>, in
    /// the half facing away from the nearest enemy HQ, so one raid can't reach both and the Side keeps
    /// a fallback. Spots a short walk from the starting HQ only.
    /// </summary>
    public bool TryPlaceSecondHq(BotWorld w, DefinitionId hq, BuildingState? ownHq)
    {
        if (ownHq == null)
        {
            return false;
        }

        Vector3 hqPos = ownHq.Position;
        BuildingState? enemyHq = w.FindNearestEnemyHq();
        Vector3 away = enemyHq != null ? hqPos - enemyHq.Position : hqPos;
        away.Y = 0f;
        float baseAngle = SimMath.LengthSquared(away) > 0.01f ? BotWorld.Atan2(away.Z, away.X) : 0f;

        float[] radii = new float[SimMath.Max(1, w.Tuning.SecondHqRingCount)];
        for (int i = 0; i < radii.Length; i++)
        {
            radii[i] = w.Tuning.SecondHqMinDistance + (i * w.Tuning.SecondHqRingStep);
        }

        // Straight back first, then out to either side, but never past side-on toward the enemy.
        int rearAngles = (RingAngleSteps / 2) + 1;
        return TryPlaceOnRings(w, hq, ownHq, baseAngle, radii, rearAngles, w.Tuning.SecondHqMinDistance)
            || TryPlaceOnClearedGround(w, hq, ownHq, radii, baseAngle, rearAngles, w.Tuning.SecondHqMinDistance);
    }
}
