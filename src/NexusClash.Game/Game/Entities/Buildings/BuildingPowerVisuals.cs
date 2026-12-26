using Godot;
using NexusClash.App;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// How a building's power looks, authored in building_power_visuals.tscn: the lamps of its own model, or of a post at its corner when that has
/// none, smoke over a fire, and a shade over the whole building while it stands without power.
/// </summary>
public sealed partial class BuildingPowerVisuals : Node3D
{
    private const string ScenePath = "res://Game/Entities/Buildings/building_power_visuals.tscn";

    [Export] private Node3D _post = null!;
    [Export] private MeshInstance3D _postLamp = null!;
    [Export] private Node3D _postWirePoint = null!;
    [Export] private GpuParticles3D _smoke = null!;
    [Export] private Material _dimLamp = null!;
    [Export] private Material _darkLamp = null!;

    /// <summary>Lies over everything but the lamps of a building without power.</summary>
    [Export] private Material _shade = null!;

    /// <summary>How low the jars of an empty Accumulator stand, of their full height.</summary>
    [Export] private float _emptyJar = 0.15f;

    private Node3D _operational = null!;
    private MeshInstance3D _lamp = null!;
    private Node3D _wirePoint = null!;
    private BuildingPowerView? _shown;

    /// <summary>Where wires reach the building.</summary>
    public Vector3 WirePoint => _wirePoint.GlobalPosition;

    /// <summary>True while the whole building is shaded.</summary>
    public bool IsShaded { get; private set; }

    public bool IsSmoking => _smoke.Emitting;

    /// <summary>What the lamps look like now.</summary>
    public PowerLook? Look => _shown?.Look;

    /// <summary>Puts the visuals at a building of <paramref name="footprint"/> whose finished meshes hang under <paramref name="operational"/>.</summary>
    /// <param name="lamp">The lamp of its own model; null for one that needs the post.</param>
    /// <param name="wirePoint">Where wires reach its own model; null for the top of the post.</param>
    /// <param name="smokePoint">Where its smoke rises; null for one without a fire.</param>
    public static BuildingPowerVisuals Create(Node3D operational, Vector2 footprint, MeshInstance3D? lamp, Node3D? wirePoint, Node3D? smokePoint)
    {
        BuildingPowerVisuals visuals = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<BuildingPowerVisuals>();
        visuals._operational = operational;
        operational.AddChild(visuals);
        visuals._post.Position = new Vector3((footprint.X * 0.5f) - 0.12f, 0f, (footprint.Y * -0.5f) + 0.12f);
        visuals._lamp = lamp ?? visuals._postLamp;
        visuals._wirePoint = wirePoint ?? visuals._postWirePoint;
        if (smokePoint != null)
        {
            visuals._smoke.Position = smokePoint.Position;
        }

        return visuals;
    }

    /// <summary>Shows <paramref name="power"/>. It does nothing while the look stays the same.</summary>
    /// <param name="stores">True for an Accumulator, whose lamps are jars that fill.</param>
    /// <param name="standsStill">True for a building that does nothing without power.</param>
    /// <param name="isWired">False for one that no wire reaches and that does without: it gets no post.</param>
    public void Show(BuildingPowerView power, bool stores, bool standsStill, bool isWired)
    {
        _post.Visible = _lamp == _postLamp && isWired;
        bool shade = standsStill && power.Look == PowerLook.Dark;
        if (shade != IsShaded)
        {
            IsShaded = shade;
            Shade(_operational, shade ? _shade : null);
        }

        BuildingPowerView look = power with { Detail = null };
        if (look == _shown)
        {
            return;
        }

        _shown = look;
        _smoke.Emitting = power.IsLit;
        bool isEmpty = stores && power.ChargePercent == 0;
        _lamp.MaterialOverride = power.Look == PowerLook.Dark || isEmpty ? _darkLamp : power.Look == PowerLook.Dim ? _dimLamp : null;
        if (stores)
        {
            _lamp.Scale = new Vector3(1f, Mathf.Lerp(_emptyJar, 1f, power.ChargePercent / 100f), 1f);
        }
    }

    private void Shade(Node node, Material? shade)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child == this || child == _lamp)
            {
                continue;
            }

            if (child is MeshInstance3D mesh)
            {
                mesh.MaterialOverlay = shade;
            }

            Shade(child, shade);
        }
    }
}
