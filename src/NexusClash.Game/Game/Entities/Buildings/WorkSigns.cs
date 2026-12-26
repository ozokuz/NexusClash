using Godot;
using NexusClash.App;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// Signs before a building that say how its Side works there, for everyone who sees it, authored in work_signs.tscn: the one for a crew that it shares with its neighbour, which is turned
/// away while they work over there, the one for a building that everybody serves first, the one of the Master's, and the crate of parts at a site that is put up from a kit.
/// </summary>
public sealed partial class WorkSigns : Node3D
{
    private const string ScenePath = "res://Game/Entities/Buildings/work_signs.tscn";

    [Export] private Node3D _swing = null!;
    [Export] private Node3D _rush = null!;

    [Export] private Node3D _master = null!;
    [Export] private Node3D _kit = null!;
    [Export] private MeshInstance3D _kitSide = null!;

    /// <summary>How far in front of the building's edge they stand.</summary>
    [Export] private float _inFront = 0.35f;

    public bool IsSwingShown => _swing.Visible;
    public bool IsRushShown => _rush.Visible;

    public bool IsMasterShown => _master.Visible;
    public bool IsKitShown => _kit.Visible;

    public static WorkSigns Create(Node3D building, Vector2 footprint)
    {
        WorkSigns signs = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<WorkSigns>();
        building.AddChild(signs);
        float front = (footprint.Y * 0.5f) + signs._inFront;
        signs._swing.Position = new Vector3((footprint.X * -0.5f) + 0.2f, 0f, front);
        signs._rush.Position = new Vector3((footprint.X * 0.5f) - 0.2f, 0f, front);
        signs._master.Position = new Vector3(0f, 0f, front);
        signs._kit.Position = new Vector3(0f, 0f, front + 0.2f);
        return signs;
    }

    public void Show(KnowHowView? shown, bool isSite, Material? side)
    {
        _master.Visible = shown?.MasterPercent != null;
        _kit.Visible = isSite && shown is { IsCopy: true };
        _kitSide.MaterialOverride = side;
        _swing.Visible = shown is { Partner.IsNone: false };
        _swing.RotationDegrees = new Vector3(0f, shown is { RestsForPartner: true } ? 75f : 0f, 0f);
        _rush.Visible = shown?.RushSeconds != null;
    }
}
