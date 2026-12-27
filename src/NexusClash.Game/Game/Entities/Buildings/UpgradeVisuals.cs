using Godot;
using NexusClash.App;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// What tells a building that was made Bigger or Cleaner from others, authored in upgrade_visuals.tscn: scaffolding around it while it is
/// closed (an HQ that grows to its next Tier has only that), then a dark tower with two stacks for a Bigger one and a white drum for a Cleaner one. In a Match mode with a Market, where there is
/// only Bigger, it stands taller with a band round its foot instead. A folded building lies low in the same scaffolding. Everyone who sees the building sees it.
/// </summary>
public sealed partial class UpgradeVisuals : Node3D
{
    private const string ScenePath = "res://Game/Entities/Buildings/upgrade_visuals.tscn";

    [Export] private FootprintRing _scaffold = null!;
    [Export] private FootprintRing _band = null!;
    [Export] private Node3D _bigger = null!;
    [Export] private Node3D _cleaner = null!;

    /// <summary>How much taller a building with a band stands.</summary>
    [Export] private float _heightFactor = 1.25f;

    /// <summary>How tall a folded building is.</summary>
    [Export] private float _foldedHeightFactor = 0.4f;

    /// <summary>How far the middle of the tower or the drum is from both edges of the footprint.</summary>
    [Export] private float _fromEdge = 0.7f;

    private Vector2 _footprint;

    public bool ShowsScaffold => _scaffold.Visible;

    /// <summary>True while it can be told from afar which of the two it is.</summary>
    public bool Shows(UpgradeKind kind) => (kind == UpgradeKind.Bigger ? _bigger : _cleaner).Visible;

    /// <summary>Puts the visuals round a building of <paramref name="footprint"/>.</summary>
    public static UpgradeVisuals Create(Node3D building, Vector2 footprint)
    {
        UpgradeVisuals visuals = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<UpgradeVisuals>();
        building.AddChild(visuals);
        visuals._footprint = footprint;
        Vector3 corner = new((footprint.X * 0.5f) - visuals._fromEdge, 0f, visuals._fromEdge - (footprint.Y * 0.5f));
        visuals._cleaner.Position = corner;
        visuals._bigger.Position = corner with { X = -corner.X };
        return visuals;
    }

    /// <summary>Shows only whether it is closed: how an HQ grows to its next Tier.</summary>
    public void ShowScaffold(bool isClosed)
    {
        ShowRing(_scaffold, isClosed);
        (_band.Visible, _bigger.Visible, _cleaner.Visible) = (false, false, false);
    }

    /// <summary>
    /// Shows how far <paramref name="upgrade"/> is, null for a building without one. The meshes under <paramref name="operational"/> lie low while it is folded; with
    /// <paramref name="stretches"/> they grow once the upgrade is done.
    /// </summary>
    public void Show(UpgradeView? upgrade, bool isFolded, Node3D? operational, bool stretches)
    {
        bool isDone = upgrade is { IsClosed: false };
        ShowRing(_scaffold, isFolded || upgrade is { IsClosed: true });
        ShowRing(_band, isDone && stretches);
        _bigger.Visible = isDone && !isFolded && !stretches && upgrade!.Kind == UpgradeKind.Bigger;
        _cleaner.Visible = isDone && !isFolded && !stretches && upgrade!.Kind == UpgradeKind.Cleaner;
        if (operational != null)
        {
            operational.Scale = new Vector3(1f, isFolded ? _foldedHeightFactor : isDone && stretches ? _heightFactor : 1f, 1f);
        }
    }

    /// <summary>Lays <paramref name="ring"/> when it is first shown, as most buildings never show both.</summary>
    private void ShowRing(FootprintRing ring, bool isShown)
    {
        if (isShown && ring.Multimesh == null)
        {
            ring.Lay(_footprint);
        }

        ring.Visible = isShown;
    }
}
