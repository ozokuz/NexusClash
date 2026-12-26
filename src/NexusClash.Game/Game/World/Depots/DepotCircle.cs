using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World.Depots;

/// <summary>
/// The circle of an HQ or a Depot on the ground, with a thin line to each building it serves, authored in depot_circle.tscn. All of it is
/// strips of one MultiMesh that follow the ground, so it costs one draw call however many buildings there are.
/// </summary>
public sealed partial class DepotCircle : MultiMeshInstance3D
{
    public const string ScenePath = "res://Game/World/Depots/depot_circle.tscn";

    /// <summary>How long a strip is, in metres; the ring has gaps between its strips and a line has none.</summary>
    [Export] private float _stripLength = 1f;
    [Export] private float _ringWidth = 0.16f;
    [Export] private float _lineWidth = 0.08f;
    [Export(PropertyHint.Range, "0,1")] private float _ringShare = 0.62f;

    /// <summary>How high over the ground it lies.</summary>
    [Export] private float _lift = 0.12f;

    private readonly List<Transform3D> _strips = [];
    private Vector3 _middle;

    /// <summary>Where the lines that are drawn end.</summary>
    public IReadOnlyList<Vector3> LineEnds { get; private set; } = [];

    /// <summary>The radius of the ring that is drawn; 0 without one.</summary>
    public float Radius { get; private set; }

    public static DepotCircle Create(Node parent)
    {
        DepotCircle circle = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<DepotCircle>();
        parent.AddChild(circle);
        return circle;
    }

    /// <summary>Draws a ring of <paramref name="radius"/> round <paramref name="middle"/> and a line from there to each of <paramref name="served"/>.</summary>
    public void Show(Vector3 middle, float radius, IReadOnlyList<Vector3> served, MapTerrain? terrain)
    {
        (_middle, Radius, LineEnds) = (middle, radius, served);
        _strips.Clear();
        int count = Mathf.Max(12, Mathf.RoundToInt(Mathf.Tau * radius / _stripLength));
        for (int i = 0; i < count; i++)
        {
            AddStrip(OnRing(middle, radius, i, count), OnRing(middle, radius, i + _ringShare, count), _ringWidth, terrain);
        }

        foreach (Vector3 end in served)
        {
            int pieces = Mathf.Max(1, Mathf.CeilToInt(new Vector2(end.X - middle.X, end.Z - middle.Z).Length() / _stripLength));
            for (int i = 0; i < pieces; i++)
            {
                AddStrip(middle.Lerp(end, i / (float)pieces), middle.Lerp(end, (i + 1) / (float)pieces), _lineWidth, terrain);
            }
        }

        Multimesh.InstanceCount = _strips.Count;
        for (int i = 0; i < _strips.Count; i++)
        {
            Multimesh.SetInstanceTransform(i, _strips[i]);
        }

        Visible = true;
    }

    /// <summary>True when the last that was drawn is a ring of <paramref name="radius"/> round <paramref name="middle"/> without lines.</summary>
    public bool IsRingAt(Vector3 middle, float radius) => Radius == radius && _middle == middle && LineEnds.Count == 0;

    private static Vector3 OnRing(Vector3 middle, float radius, float step, int count)
    {
        float angle = step / count * Mathf.Tau;
        return middle + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
    }

    private void AddStrip(Vector3 from, Vector3 to, float width, MapTerrain? terrain)
    {
        (from, to) = (OnGround(from, terrain), OnGround(to, terrain));
        Vector3 along = to - from;
        Vector3 right = Vector3.Up.Cross(along);
        if (right.LengthSquared() < 1e-6f)
        {
            return;
        }

        right = right.Normalized();
        Vector3 up = along.Normalized().Cross(right);
        _strips.Add(new Transform3D(new Basis(right * width, up, along), (from + to) * 0.5f));
    }

    private Vector3 OnGround(Vector3 point, MapTerrain? terrain) =>
        (terrain == null ? point : terrain.OnGround(point.ToNumerics()).ToGodot()) + (Vector3.Up * _lift);
}
