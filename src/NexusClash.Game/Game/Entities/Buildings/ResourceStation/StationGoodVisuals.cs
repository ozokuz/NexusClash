using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings.ResourceStation;

/// <summary>
/// Shows which Good a Resource Station takes, so that one scene does for every Raw resource
/// (any_good_station.tscn): its icon on the roof, and its colour on what lies beside it.
/// </summary>
public sealed partial class StationGoodVisuals : Node3D
{
    [Export] private Building _station = null!;
    [Export] private Sprite3D _icon = null!;
    [Export] private MeshInstance3D[] _inGoodsColor = [];

    public override void _Ready()
    {
        if (!_station.TryGetStationGood(out DefinitionId good))
        {
            return;
        }

        _icon.Texture = GoodCatalog.GetIcon(good);
        StandardMaterial3D material = new() { AlbedoColor = GoodCatalog.GetBarColor(good) };
        foreach (MeshInstance3D mesh in _inGoodsColor)
        {
            mesh.MaterialOverride = material;
        }
    }
}
