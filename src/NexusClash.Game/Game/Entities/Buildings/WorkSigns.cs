using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// Signs before a building that say how its Side works there, for everyone who sees it, authored in work_signs.tscn: the one for a crew that it shares with its neighbour, which is turned
/// away while they work over there, the one for a building that everybody serves first, the one for a post of fighters, the pitchfork of a levy, the flag of a colony, what rations people get there, which Good somebody promised there before the next Storm,
/// the one of the Master's, and the crate of parts at a site that is put up from a kit.
/// </summary>
public sealed partial class WorkSigns : Node3D
{
    private const string ScenePath = "res://Game/Entities/Buildings/work_signs.tscn";

    [Export] private Node3D _swing = null!;
    [Export] private Node3D _rush = null!;
    [Export] private Node3D _rations = null!;
    [Export] private Node3D _promise = null!;
    [Export] private Node3D _post = null!;
    [Export] private Node3D _levy = null!;
    [Export] private Node3D _colony = null!;
    [Export] private MeshInstance3D _colonySide = null!;

    /// <summary>What is on the sign of rations, one for each step.</summary>
    [Export] private Node3D[] _rationSteps = [];

    [Export] private Node3D _master = null!;
    [Export] private Node3D _kit = null!;
    [Export] private MeshInstance3D _kitSide = null!;

    /// <summary>How far in front of the building's edge they stand.</summary>
    [Export] private float _inFront = 0.35f;

    public bool IsSwingShown => _swing.Visible;
    public bool IsRushShown => _rush.Visible;

    public bool IsPostShown => _post.Visible;
    public bool IsLevyShown => _levy.Visible;
    public bool IsColonyShown => _colony.Visible;

    /// <summary>The number of the step on the sign of rations; null while there is none.</summary>
    public int? ShownRations => _rations.Visible ? System.Array.FindIndex(_rationSteps, step => step.Visible) : null;

    /// <summary>The Good on the sign of a promise; null while there is none.</summary>
    public DefinitionId? ShownPromise { get; private set; }
    public bool IsMasterShown => _master.Visible;
    public bool IsKitShown => _kit.Visible;

    public static WorkSigns Create(Node3D building, Vector2 footprint)
    {
        WorkSigns signs = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<WorkSigns>();
        building.AddChild(signs);
        float front = (footprint.Y * 0.5f) + signs._inFront;
        signs._swing.Position = new Vector3((footprint.X * -0.5f) + 0.2f, 0f, front);
        signs._rush.Position = new Vector3((footprint.X * 0.5f) - 0.2f, 0f, front);
        signs._rations.Position = new Vector3((footprint.X * -0.5f) + 0.85f, 0f, front);
        signs._promise.Position = new Vector3((footprint.X * 0.5f) - 0.85f, 0f, front);
        signs._post.Position = new Vector3((footprint.X * 0.5f) - 0.2f, 0f, -front);
        signs._levy.Position = new Vector3(0.5f, signs._levy.Position.Y, front + 0.4f);
        signs._colony.Position = new Vector3((footprint.X * -0.5f) - 0.3f, 0f, front + 0.3f);
        signs._master.Position = new Vector3(0f, 0f, front);
        signs._kit.Position = new Vector3(0f, 0f, front + 0.2f);
        return signs;
    }

    public void Show(KnowHowView? shown, MatchGoods? goods, bool isSite, Material? side)
    {
        _master.Visible = shown?.MasterPercent != null;
        _kit.Visible = isSite && shown is { IsCopy: true };
        _kitSide.MaterialOverride = side;
        ShowPromise(shown?.Promised, goods);
        _swing.Visible = shown is { IsTied: true };
        _swing.RotationDegrees = new Vector3(0f, shown is { RestsForPartner: true } ? 75f : 0f, 0f);
        _rush.Visible = shown?.RushSeconds != null;
        _post.Visible = shown?.Posted > 0;
        _levy.Visible = shown?.LevySeconds != null;
        _colony.Visible = shown is { IsColony: true };
        _colonySide.MaterialOverride = side;
        _rations.Visible = shown?.Rations != null;
        for (int i = 0; i < _rationSteps.Length; i++)
        {
            _rationSteps[i].Visible = i == shown?.Rations;
        }
    }

    private void ShowPromise(DefinitionId? good, MatchGoods? goods)
    {
        if (good == ShownPromise)
        {
            return;
        }

        ShownPromise = good;
        _promise.Visible = good != null;
        if (good is DefinitionId promised && _promise.FindChild("Goods", owned: false) is MeshInstance3D mesh && mesh.GetActiveMaterial(0) is StandardMaterial3D material)
        {
            var painted = (StandardMaterial3D)material.Duplicate();
            painted.AlbedoColor = goods?.Find(promised)?.BarColor ?? Colors.White;
            mesh.MaterialOverride = painted;
        }
    }
}
