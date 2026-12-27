using Godot;
using NexusClash.App;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.StormCellar;

/// <summary>The hatch of a cellar beside a building, authored in storm_cellar.tscn: it stands open while people dig and until the Storm, and is shut while nobody gets out.</summary>
public sealed partial class CellarVisuals : Node3D
{
    private const string ScenePath = "res://Game/Entities/Buildings/StormCellar/storm_cellar.tscn";

    [Export] private Node3D _leafLeft = null!;
    [Export] private Node3D _leafRight = null!;

    /// <summary>How far the leaves stand open, in degrees.</summary>
    [Export] private float _openDegrees = 120f;

    /// <summary>How far from the wall its middle lies.</summary>
    [Export] private float _fromWall = 0.5f;

    private float _openShare = 1f;

    /// <summary>True once the hatch is shut or shutting.</summary>
    public bool IsShut { get; private set; }

    /// <summary>Digs one at the side of <paramref name="building"/>, with its back to the wall.</summary>
    public static CellarVisuals Create(Node3D building, Vector2 footprint)
    {
        CellarVisuals cellar = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<CellarVisuals>();
        building.AddChild(cellar);
        cellar.Position = new Vector3((footprint.X * 0.5f) + cellar._fromWall, 0f, 0f);
        cellar.RotationDegrees = new Vector3(0f, 90f, 0f);
        return cellar;
    }

    public void Show(KnowHowView? shown)
    {
        Visible = shown is { CellarPlaces: > 0 };
        IsShut = shown is { IsHatchShut: true };
    }

    public override void _Process(double delta)
    {
        _openShare = Mathf.MoveToward(_openShare, IsShut ? 0f : 1f, (float)delta * 1.5f);
        _leafLeft.RotationDegrees = _leafLeft.RotationDegrees with { Z = _openDegrees * _openShare };
        _leafRight.RotationDegrees = _leafRight.RotationDegrees with { Z = _openDegrees * _openShare };
    }
}
