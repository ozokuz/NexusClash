using System.Numerics;

namespace NexusClash.Simulation.Orders;

/// <summary>
/// A rectangle on the ground that Workers clear, turned as the player saw it. A piece belongs to it when its middle does.
/// </summary>
/// <param name="Center">Its middle.</param>
/// <param name="HalfWidth">How far it reaches from there to each side along its own X axis, in metres.</param>
/// <param name="HalfDepth">The same along its own Z axis.</param>
/// <param name="Turn">How far its X axis is turned from +X towards +Z, in hundredths of a degree: whole numbers, so that it is the same wherever it comes from.</param>
public readonly record struct ClearArea(Vector3 Center, float HalfWidth, float HalfDepth, int Turn)
{
    /// <summary>A whole turn.</summary>
    public const int FullTurn = 36_000;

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
        return SimMath.Abs((x * along.X) + (z * along.Z)) <= HalfWidth && SimMath.Abs((z * along.X) - (x * along.Z)) <= HalfDepth;
    }
}
