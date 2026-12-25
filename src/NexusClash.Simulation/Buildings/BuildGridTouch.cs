using System.Numerics;

namespace NexusClash.Simulation.Buildings;

/// <summary>Whether two footprints on the Build grid stand side by side.</summary>
public static class BuildGridTouch
{
    /// <summary>Float slack, far below a cell: footprints lie on whole cells.</summary>
    private const float Tolerance = 0.01f;

    /// <summary>
    /// True when footprint <paramref name="a"/> (X by Z in metres, turned already) around <paramref name="centerA"/> shares at
    /// least one cell edge with <paramref name="b"/> around <paramref name="centerB"/>. A shared corner is none, and neither is overlap.
    /// </summary>
    public static bool Touches(Vector3 centerA, Vector2 a, Vector3 centerB, Vector2 b)
    {
        float gapX = SimMath.Abs(centerA.X - centerB.X) - ((a.X + b.X) * 0.5f);
        float gapZ = SimMath.Abs(centerA.Z - centerB.Z) - ((a.Y + b.Y) * 0.5f);
        return (IsFlush(gapX) && SharesACell(gapZ)) || (IsFlush(gapZ) && SharesACell(gapX));
    }

    private static bool IsFlush(float gap) => SimMath.Abs(gap) <= Tolerance;

    private static bool SharesACell(float gap) => gap <= Tolerance - BuildGrid.CellSize;
}
