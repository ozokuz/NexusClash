using Godot;

namespace NexusClash.World.Storm;

/// <summary>A bolt of Lightning that comes down on its own origin and is gone a moment later. Every one is jagged in its own way; that is only looks.</summary>
public sealed partial class LightningBolt : MeshInstance3D
{
    [Export] private float _seconds = 0.45f;
    [Export] private float _height = 26f;
    [Export] private int _bends = 9;
    [Export] private float _width = 0.16f;
    [Export] private float _sway = 1.3f;

    private float _age;

    public override void _Ready()
    {
        SurfaceTool made = new();
        made.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 from = Vector3.Zero;
        for (int i = 1; i <= _bends; i++)
        {
            float up = _height * i / _bends;
            Vector3 to = new((float)GD.RandRange(-_sway, _sway), up, (float)GD.RandRange(-_sway, _sway));
            AddSegment(made, from, to, _width * (0.6f + (0.8f * i / _bends)));
            if (i is > 2 and < 7)
            {
                AddSegment(made, to, to + new Vector3((float)GD.RandRange(-2.6, 2.6), -1.6f, (float)GD.RandRange(-1.4, 1.4)), _width * 0.45f);
            }

            from = to;
        }

        Mesh = made.Commit();
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age >= _seconds)
        {
            QueueFree();
            return;
        }

        // It flares up a second time before it goes.
        float share = _age / _seconds;
        Transparency = share is > 0.35f and < 0.5f ? 0.75f : Mathf.Max(0f, (share - 0.5f) * 2f);
    }

    /// <summary>Two crossed strips, so it shows from every side.</summary>
    private static void AddSegment(SurfaceTool made, Vector3 from, Vector3 to, float width)
    {
        foreach (Vector3 side in new[] { Vector3.Right, Vector3.Back })
        {
            Vector3 half = side * (width * 0.5f);
            foreach (Vector3 corner in new[] { from - half, from + half, to + half, from - half, to + half, to - half })
            {
                made.AddVertex(corner);
            }
        }
    }
}
