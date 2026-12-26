using System.Collections.Generic;
using System.Numerics;

namespace NexusClash.Simulation.Navigation;

/// <summary>
/// A footprint that cuts a hole in the navmesh: a building, a Construction site or a Deposit. A
/// box of <see cref="Size"/> (X by Z, in metres) standing on the ground at <see cref="Center"/>,
/// turned by <see cref="YawRadians"/> about the vertical axis. The hole is the footprint itself,
/// not grown by the agent radius, as Godot's carving obstacles did.
/// </summary>
/// <param name="PassWidth">
/// How wide a way leads through its middle, across its longer side, in metres; 0 for something solid. What stands beside the way is a hole like any other.
/// </param>
/// <param name="Keeper">Who keeps that way shut: 0 while it is open for all, else the <see cref="Matches.TeamId.Index"/> of a Team plus one. Its polygons are closed to whoever asks with that bit.</param>
public readonly record struct NavFootprint(Vector3 Center, Vector2 Size, float YawRadians = 0f, float PassWidth = 0f, int Keeper = 0)
{
    /// <summary>What of it is solid: all of it, or the two parts beside the way through.</summary>
    public IEnumerable<NavFootprint> Parts()
    {
        if (PassWidth <= 0f)
        {
            yield return this;
            yield break;
        }

        bool isAlongX = Size.X >= Size.Y;
        float width = ((isAlongX ? Size.X : Size.Y) - PassWidth) * 0.5f;
        float away = (PassWidth + width) * 0.5f;
        Vector2 size = isAlongX ? new Vector2(width, Size.Y) : new Vector2(Size.X, width);
        yield return Part(isAlongX ? new Vector2(-away, 0f) : new Vector2(0f, -away), size);
        yield return Part(isAlongX ? new Vector2(away, 0f) : new Vector2(0f, away), size);
    }

    /// <summary>The way through its middle, as a footprint of its own.</summary>
    public NavFootprint Pass() => Part(Vector2.Zero, Size.X >= Size.Y ? new Vector2(PassWidth, Size.Y) : new Vector2(Size.X, PassWidth));

    private NavFootprint Part(Vector2 offset, Vector2 size)
    {
        float cos = (float)SimMath.Cos(YawRadians);
        float sin = (float)SimMath.Sin(YawRadians);
        return new NavFootprint(Center + new Vector3((offset.X * cos) + (offset.Y * sin), 0f, (offset.Y * cos) - (offset.X * sin)), size, YawRadians);
    }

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
