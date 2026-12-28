using System.IO;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Orders;

/// <summary>
/// Ground a player painted with a round brush: everything no further than its radius from a line through some corners. It is in whole steps, so that it is the same wherever it
/// comes from, and small on its way there, however many pieces it takes.
/// </summary>
/// <param name="Radius">The brush, in steps of 1 / <see cref="StepsPerMetre"/> m.</param>
/// <param name="Corners">Where the brush went, in order; one for a single dab.</param>
public sealed record ClearStroke(int Radius, ValueList<ClearStroke.Corner> Corners)
{
    public const int StepsPerMetre = 8;

    /// <summary>The bounds of a stroke that an Order may name. They bound what a client can ask for, and are no tuning.</summary>
    public const int MostCorners = 128;
    public const int LeastRadius = StepsPerMetre / 2;
    public const int MostRadius = 16 * StepsPerMetre;
    private const int FurthestCorner = 4096 * StepsPerMetre;

    /// <summary>A place on the ground, in steps.</summary>
    public readonly record struct Corner(int X, int Z)
    {
        public static Corner At(Vector3 place) => new((int)SimMath.Round(place.X * StepsPerMetre), (int)SimMath.Round(place.Z * StepsPerMetre));

        public Vector3 Place => new((float)X / StepsPerMetre, 0f, (float)Z / StepsPerMetre);
    }

    /// <summary>False for one no brush can have painted.</summary>
    public bool IsValid
    {
        get
        {
            if (Radius is < LeastRadius or > MostRadius || Corners.Count is 0 or > MostCorners)
            {
                return false;
            }

            foreach (Corner corner in Corners)
            {
                if (corner.X is < -FurthestCorner or > FurthestCorner || corner.Z is < -FurthestCorner or > FurthestCorner)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public bool Contains(Vector3 point)
    {
        float x = point.X * StepsPerMetre;
        float z = point.Z * StepsPerMetre;
        float reach = (float)Radius * Radius;
        for (int i = 0; i < Corners.Count; i++)
        {
            Corner to = Corners[i];
            Corner from = i == 0 ? to : Corners[i - 1];
            float alongX = to.X - from.X;
            float alongZ = to.Z - from.Z;
            float length = (alongX * alongX) + (alongZ * alongZ);
            float share = length > 0f ? SimMath.Clamp((((x - from.X) * alongX) + ((z - from.Z) * alongZ)) / length, 0f, 1f) : 0f;
            float awayX = x - from.X - (alongX * share);
            float awayZ = z - from.Z - (alongZ * share);
            if ((awayX * awayX) + (awayZ * awayZ) <= reach)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Each corner goes by how far it is from the one before, which takes two bytes or so on the wire.</summary>
    internal static ClearStroke Walk(IStateWalker walker, ClearStroke? stroke)
    {
        int radius = stroke?.Radius ?? 0;
        int count = stroke?.Corners.Count ?? 0;
        walker.Walk(ref radius);
        walker.Walk(ref count);
        if (count is < 0 or > MostCorners)
        {
            throw new InvalidDataException($"{count} is not a count of corners.");
        }

        var corners = new Corner[count];
        Corner last = default;
        for (int i = 0; i < count; i++)
        {
            Corner corner = walker.IsReading ? default : stroke!.Corners[i];
            int x = corner.X - last.X;
            int z = corner.Z - last.Z;
            walker.Walk(ref x);
            walker.Walk(ref z);
            corners[i] = last = new Corner(last.X + x, last.Z + z);
        }

        return stroke ?? new ClearStroke(radius, [.. corners]);
    }
}
