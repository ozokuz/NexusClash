using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.EverburningFurnace;

/// <summary>The one fire of an Everburning Furnace, seen through all of its doors. Without fuel it goes dark and the walls begin to crack, for everyone to see.</summary>
public sealed partial class FurnaceVisuals : KnowHowVisuals
{
    [Export] private MeshInstance3D _fire = null!;
    [Export] private Node3D _cracks = null!;
    [Export] private Material _coldFire = null!;

    public bool IsGoingCold => _cracks.Visible;

    protected override void Show(BuildingView building)
    {
        bool isCold = building.KnowHow?.SecondsToFallIn != null;
        if (isCold != IsGoingCold)
        {
            _cracks.Visible = isCold;
            _fire.MaterialOverride = isCold ? _coldFire : null;
        }
    }
}
