using System.Collections.Generic;
using System.Linq;
using Godot;

namespace NexusClash.Entities.Buildings;

/// <summary>Something large that stands over ground where people work: the nearer the camera is, the more of what is under it shows through.</summary>
public sealed partial class NearCameraFade : Node
{
    [Export] private Node3D _model = null!;

    /// <summary>How far the camera is where it begins to fade, and where it has faded as far as it does, in metres.</summary>
    [Export] private float _beginsAt = 28f;
    [Export] private float _endsAt = 18f;

    /// <summary>How much of it is gone then, of 1.</summary>
    [Export] private float _most = 0.8f;

    private List<GeometryInstance3D> _parts = [];

    /// <summary>How much of it is gone now, of 1.</summary>
    public float Faded { get; private set; }

    public override void _Ready() => _parts = [.. _model.FindChildren("*", nameof(GeometryInstance3D), owned: false).OfType<GeometryInstance3D>()];

    public override void _Process(double delta)
    {
        if (GetViewport().GetCamera3D() is not Camera3D camera)
        {
            return;
        }

        float distance = camera.GlobalPosition.DistanceTo(_model.GlobalPosition);
        float faded = Mathf.Snapped(_most * Mathf.Clamp((_beginsAt - distance) / (_beginsAt - _endsAt), 0f, 1f), 0.02f);
        if (faded == Faded)
        {
            return;
        }

        Faded = faded;
        foreach (GeometryInstance3D part in _parts)
        {
            part.Transparency = faded;
        }
    }
}
