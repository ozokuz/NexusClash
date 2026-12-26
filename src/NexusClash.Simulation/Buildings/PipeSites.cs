using System.Numerics;

namespace NexusClash.Simulation.Buildings;

/// <summary>Where the end of a pipe can stand: right beside the building it belongs to.</summary>
public static class PipeSites
{
    /// <summary>How far two footprints that stand flush may be from each other: float slack, far below a cell.</summary>
    private const float Slack = 0.1f;

    /// <summary>True when the two share a part of an edge; a corner isn't enough.</summary>
    public static bool AreFlush(Vector3 center, Vector2 footprint, Vector3 otherCenter, Vector2 otherFootprint)
    {
        float gapX = SimMath.Abs(center.X - otherCenter.X) - ((footprint.X + otherFootprint.X) * 0.5f);
        float gapZ = SimMath.Abs(center.Z - otherCenter.Z) - ((footprint.Y + otherFootprint.Y) * 0.5f);
        return gapX < Slack && gapZ < Slack && (gapX < -Slack || gapZ < -Slack);
    }
}
