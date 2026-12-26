using Godot;
using NexusClash.App;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// Signs before a building that say how its Side works there, for everyone who sees it, authored in work_signs.tscn: the one for a crew that it shares with its neighbour, which is turned
/// away while they work over there, the one for a building that everybody serves first, and what rations people get there.
/// </summary>
public sealed partial class WorkSigns : Node3D
{
    private const string ScenePath = "res://Game/Entities/Buildings/work_signs.tscn";

    [Export] private Node3D _swing = null!;
    [Export] private Node3D _rush = null!;
    [Export] private Node3D _rations = null!;

    /// <summary>What is on the sign of rations, one for each step.</summary>
    [Export] private Node3D[] _rationSteps = [];

    /// <summary>How far in front of the building's edge they stand.</summary>
    [Export] private float _inFront = 0.35f;

    public bool IsSwingShown => _swing.Visible;
    public bool IsRushShown => _rush.Visible;

    /// <summary>The number of the step on the sign of rations; null while there is none.</summary>
    public int? ShownRations => _rations.Visible ? System.Array.FindIndex(_rationSteps, step => step.Visible) : null;

    public static WorkSigns Create(Node3D building, Vector2 footprint)
    {
        WorkSigns signs = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<WorkSigns>();
        building.AddChild(signs);
        float front = (footprint.Y * 0.5f) + signs._inFront;
        signs._swing.Position = new Vector3((footprint.X * -0.5f) + 0.2f, 0f, front);
        signs._rush.Position = new Vector3((footprint.X * 0.5f) - 0.2f, 0f, front);
        signs._rations.Position = new Vector3((footprint.X * -0.5f) + 0.85f, 0f, front);
        return signs;
    }

    public void Show(KnowHowView? shown)
    {
        _swing.Visible = shown is { Partner.IsNone: false };
        _swing.RotationDegrees = new Vector3(0f, shown is { RestsForPartner: true } ? 75f : 0f, 0f);
        _rush.Visible = shown?.RushSeconds != null;
        _rations.Visible = shown?.Rations != null;
        for (int i = 0; i < _rationSteps.Length; i++)
        {
            _rationSteps[i].Visible = i == shown?.Rations;
        }
    }
}
