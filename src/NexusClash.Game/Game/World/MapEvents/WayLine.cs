using System;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.MapEvents;

/// <summary>A broad line on the ground along the way that something of an event takes.</summary>
public sealed partial class WayLine : MeshInstance3D
{
    /// <summary>How far apart the points are at which it follows the ground, in metres.</summary>
    private const float Step = 1f;

    [Export] private Material _material = null!;
    [Export] private float _width = 0.5f;
    [Export] private float _above = 0.08f;

    private ValueList<System.Numerics.Vector3> _way = [];

    public void Draw(ValueList<System.Numerics.Vector3> way, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(match);
        Visible = way.Count > 1;
        if (way == _way || way.Count < 2)
        {
            return;
        }

        _way = way;
        ImmediateMesh mesh = new();
        for (int i = 1; i < way.Count; i++)
        {
            (Vector3 from, Vector3 to) = (way[i - 1].ToGodot(), way[i].ToGodot());
            Vector3 along = new(to.X - from.X, 0f, to.Z - from.Z);
            if (along.LengthSquared() < 0.01f)
            {
                continue;
            }

            Vector3 aside = along.Normalized().Cross(Vector3.Up) * (_width * 0.5f);
            int steps = Mathf.Max(1, Mathf.CeilToInt(along.Length() / Step));
            mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip, _material);
            for (int step = 0; step <= steps; step++)
            {
                Vector3 point = from.Lerp(to, step / (float)steps);
                foreach (Vector3 edge in new[] { point - aside, point + aside })
                {
                    mesh.SurfaceSetNormal(Vector3.Up);
                    mesh.SurfaceAddVertex(match.OnGround(edge) + (Vector3.Up * _above));
                }
            }

            mesh.SurfaceEnd();
        }

        TopLevel = true;
        GlobalTransform = Transform3D.Identity;
        Mesh = mesh;
    }
}
