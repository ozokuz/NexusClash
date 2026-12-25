using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>An axis-aligned rectangle on the ground: X along world X, Y along world Z, in metres.</summary>
public readonly record struct GroundRect(Vector2 Position, Vector2 Size)
{
    public GroundRect(float x, float z, Vector2 size)
        : this(new Vector2(x, z), size)
    {
    }

    /// <summary>The rectangle of <paramref name="size"/> centred on <paramref name="center"/>.</summary>
    public static GroundRect Around(Vector3 center, Vector2 size) => new(new Vector2(center.X, center.Z) - (size * 0.5f), size);

    /// <summary>The corner opposite <see cref="Position"/>.</summary>
    public Vector2 End => Position + Size;
}
