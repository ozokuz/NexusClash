using System.Numerics;

namespace NexusClash.Simulation.Navigation;

/// <summary>
/// A footprint that cuts a hole in the navmesh: a building, a Construction site or a Deposit. A
/// box of <see cref="Size"/> (X by Z, in metres) standing on the ground at <see cref="Center"/>,
/// turned by <see cref="YawRadians"/> about the vertical axis. The hole is the footprint itself,
/// not grown by the agent radius, as Godot's carving obstacles did.
/// </summary>
public readonly record struct NavFootprint(Vector3 Center, Vector2 Size, float YawRadians = 0f)
{
    /// <summary>The footprint's corners on the ground plane (X, Z), counter-clockwise seen from above.</summary>
    public Vector2[] Corners()
    {
        float hx = Size.X * 0.5f;
        float hz = Size.Y * 0.5f;
        Vector2[] local = { new(-hx, -hz), new(-hx, hz), new(hx, hz), new(hx, -hz) };
        if (YawRadians == 0f)
        {
            for (int i = 0; i < local.Length; i++)
            {
                local[i] += new Vector2(Center.X, Center.Z);
            }

            return local;
        }

        // A yaw turns X towards -Z, as a Godot Node3D's rotation about Y does.
        float cos = (float)SimMath.Cos(YawRadians);
        float sin = (float)SimMath.Sin(YawRadians);
        for (int i = 0; i < local.Length; i++)
        {
            Vector2 p = local[i];
            local[i] = new Vector2(Center.X + p.X * cos + p.Y * sin, Center.Z - p.X * sin + p.Y * cos);
        }

        return local;
    }
}
