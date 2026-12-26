using System.Collections.Generic;
using Godot;

namespace NexusClash.World.Power;

/// <summary>Draws wires that sag between two points, authored in power_views.tscn: all of them are pieces of one MultiMesh, so they cost one draw call.</summary>
public sealed partial class PowerWireLayer : MultiMeshInstance3D
{
    /// <summary>How many straight pieces a wire is made of.</summary>
    [Export] private int _pieces = 6;
    [Export] private float _thickness = 0.07f;

    /// <summary>How far the middle hangs down, of the wire's length.</summary>
    [Export] private float _sag = 0.09f;
    [Export] private Color _live = new(0.93f, 0.66f, 0.3f);
    [Export] private Color _dead = new(0.1f, 0.1f, 0.12f);

    /// <summary>The wires that are drawn.</summary>
    public IReadOnlyList<PowerWire> Wires { get; private set; } = [];

    public void Draw(IReadOnlyList<PowerWire> wires)
    {
        Wires = wires;
        Multimesh.InstanceCount = wires.Count * _pieces;
        int at = 0;
        foreach (PowerWire wire in wires)
        {
            float sag = wire.From.DistanceTo(wire.To) * _sag;
            Vector3 start = wire.From;
            for (int i = 1; i <= _pieces; i++)
            {
                float share = i / (float)_pieces;
                Vector3 end = wire.From.Lerp(wire.To, share) + (Vector3.Down * (4f * sag * share * (1f - share)));
                Multimesh.SetInstanceTransform(at, PieceBetween(start, end));
                Multimesh.SetInstanceColor(at, wire.IsLive ? _live : _dead);
                (start, at) = (end, at + 1);
            }
        }
    }

    private Transform3D PieceBetween(Vector3 start, Vector3 end)
    {
        Vector3 along = end - start;
        Vector3 right = Vector3.Up.Cross(along);
        right = right.LengthSquared() < 1e-6f ? Vector3.Right : right.Normalized();
        Vector3 up = along.Normalized().Cross(right);
        return new Transform3D(new Basis(right * _thickness, up * _thickness, along), (start + end) * 0.5f);
    }
}

/// <summary>A wire between two places over the ground, and whether power runs through it.</summary>
public readonly record struct PowerWire(Vector3 From, Vector3 To, bool IsLive);
