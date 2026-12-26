using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.StormweedField;

/// <summary>A field shows how its crop stands; everybody who sees it knows when it is ripe.</summary>
public sealed partial class CropVisuals : KnowHowVisuals
{
    /// <summary>What stands in it, in the order of <see cref="CropStage"/>.</summary>
    [Export] private Node3D[] _stages = [];

    public CropStage Shown { get; private set; }

    protected override void Show(BuildingView building)
    {
        Shown = building.KnowHow?.Crop?.Stage ?? CropStage.Sown;
        for (int i = 0; i < _stages.Length; i++)
        {
            _stages[i].Visible = i == (int)Shown;
        }
    }
}
