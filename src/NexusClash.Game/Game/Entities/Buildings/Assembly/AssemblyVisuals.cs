using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.Assembly;

/// <summary>The paper on an Assembly Table, which lies there while all vote and as long as the law holds.</summary>
public sealed partial class AssemblyVisuals : KnowHowVisuals
{
    [Export] private Node3D _law = null!;

    public bool ShowsLaw => _law.Visible;

    protected override void Show(BuildingView building) => _law.Visible = Match?.LastView?.Assembly is { } assembly && (assembly.Open ?? assembly.Law) != null;
}
