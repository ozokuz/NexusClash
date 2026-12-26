using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// One planar quad of ground, corners in order <see cref="A"/>, <see cref="B"/>, <see cref="C"/>,
/// <see cref="D"/>. It splits into the triangles (A, B, C) and (A, C, D).
/// </summary>
public readonly record struct GroundQuad(Vector3 A, Vector3 B, Vector3 C, Vector3 D)
{
    /// <summary>Level ground of <paramref name="size"/> (X by Z) round <paramref name="center"/>.</summary>
    public static GroundQuad Level(Vector3 center, Vector2 size)
    {
        float x = size.X * 0.5f;
        float z = size.Y * 0.5f;
        return new(center + new Vector3(-x, 0f, -z), center + new Vector3(x, 0f, -z), center + new Vector3(x, 0f, z), center + new Vector3(-x, 0f, z));
    }
}
