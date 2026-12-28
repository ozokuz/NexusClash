using System.Numerics;

namespace NexusClash.Simulation.Orders;

/// <summary>
/// A rectangle on the ground that Workers clear, turned as the player saw it, or the ground a player painted (<see cref="Stroke"/>). A piece belongs to it when its middle does.
/// </summary>
/// <param name="Center">Its middle.</param>
/// <param name="HalfWidth">How far it reaches from there to each side along its own X axis, in metres.</param>
/// <param name="HalfDepth">The same along its own Z axis.</param>
/// <param name="Turn">How far its X axis is turned from +X towards +Z, in hundredths of a degree: whole numbers, so that it is the same wherever it comes from.</param>
public readonly record struct ClearArea(Vector3 Center, float HalfWidth, float HalfDepth, int Turn)
{
    /// <summary>A whole turn.</summary>
    public const int FullTurn = 36_000;

    /// <summary>What was painted; null for the whole rectangle, which otherwise only lies round it.</summary>
    public ClearStroke? Stroke { get; init; }

    /// <summary>The ground of <paramref name="stroke"/>.</summary>
    public static ClearArea Of(ClearStroke stroke)
    {
        System.ArgumentNullException.ThrowIfNull(stroke);
        Vector3 low = new(float.PositiveInfinity, 0f, float.PositiveInfinity);
        Vector3 high = -low;
        foreach (ClearStroke.Corner corner in stroke.Corners)
        {
            low = Vector3.Min(low, corner.Place);
            high = Vector3.Max(high, corner.Place);
        }

        if (stroke.Corners.Count == 0)
        {
            (low, high) = (default, default);
        }

        float radius = (float)stroke.Radius / ClearStroke.StepsPerMetre;
        return new ClearArea((low + high) * 0.5f, ((high.X - low.X) * 0.5f) + radius, ((high.Z - low.Z) * 0.5f) + radius, 0) { Stroke = stroke };
    }

    /// <summary>Its own X axis on the ground.</summary>
    public Vector3 Along => SimMath.Direction(Turn * SimMath.Pi / (FullTurn / 2));

    /// <summary>How far it reaches from its middle along X and Z of the Map.</summary>
    public Vector2 Reach
    {
        get
        {
            Vector3 along = Along;
            return new Vector2(
                (HalfWidth * SimMath.Abs(along.X)) + (HalfDepth * SimMath.Abs(along.Z)),
                (HalfWidth * SimMath.Abs(along.Z)) + (HalfDepth * SimMath.Abs(along.X)));
        }
    }

    public bool Contains(Vector3 point)
    {
        Vector3 along = Along;
        float x = point.X - Center.X;
        float z = point.Z - Center.Z;
        return SimMath.Abs((x * along.X) + (z * along.Z)) <= HalfWidth && SimMath.Abs((z * along.X) - (x * along.Z)) <= HalfDepth
            && Stroke?.Contains(point) != false;
    }
}
