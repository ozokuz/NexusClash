using Godot;
using NexusClash.App;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// What tells a building that was made Bigger from others, authored in bigger_visuals.tscn: scaffolding around it while it is closed, and a
/// taller building with a band round its foot from then on. Everyone who sees the building sees it.
/// </summary>
public sealed partial class BiggerVisuals : Node3D
{
    private const string ScenePath = "res://Game/Entities/Buildings/bigger_visuals.tscn";

    [Export] private Node3D _scaffold = null!;
    [Export] private Node3D _band = null!;
    /// <summary>How much taller the building stands once it is done.</summary>
    [Export] private float _heightFactor = 1.25f;

    public bool ShowsScaffold => _scaffold.Visible;

    /// <summary>Puts the visuals round a building of <paramref name="footprint"/>. They are authored for a footprint of one metre.</summary>
    public static BiggerVisuals Create(Node3D building, Vector2 footprint)
    {
        BiggerVisuals visuals = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<BiggerVisuals>();
        building.AddChild(visuals);
        visuals._scaffold.Scale = new Vector3(footprint.X, 1f, footprint.Y);
        visuals._band.Scale = new Vector3(footprint.X, 1f, footprint.Y);
        return visuals;
    }

    /// <summary>Shows how far <paramref name="bigger"/> is, and stretches the meshes under <paramref name="operational"/> once it is done.</summary>
    public void Show(BiggerView bigger, Node3D? operational)
    {
        _scaffold.Visible = bigger.IsClosed;
        _band.Visible = !bigger.IsClosed;
        if (operational != null)
        {
            operational.Scale = new Vector3(1f, bigger.IsClosed ? 1f : _heightFactor, 1f);
        }
    }
}
