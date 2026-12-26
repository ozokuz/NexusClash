using Godot;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World;

/// <summary>A flat strip that lies on the ground, as one instance of a MultiMesh of 1 × 1 planes: what rings and lines on the Map are made of.</summary>
public static class GroundStrip
{
    /// <summary>The strip from <paramref name="from"/> to <paramref name="to"/>, <paramref name="lift"/> over the ground; null for one without any length.</summary>
    public static Transform3D? Between(Vector3 from, Vector3 to, float width, float lift, MapTerrain? terrain)
    {
        (from, to) = (OnGround(from, lift, terrain), OnGround(to, lift, terrain));
        Vector3 along = to - from;
        Vector3 right = Vector3.Up.Cross(along);
        if (right.LengthSquared() < 1e-6f)
        {
            return null;
        }

        right = right.Normalized();
        Vector3 up = along.Normalized().Cross(right);
        return new Transform3D(new Basis(right * width, up, along), (from + to) * 0.5f);
    }

    private static Vector3 OnGround(Vector3 point, float lift, MapTerrain? terrain) =>
        (terrain == null ? point : terrain.OnGround(point.ToNumerics()).ToGodot()) + (Vector3.Up * lift);
}
