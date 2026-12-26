using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.FieldLaboratory;

/// <summary>Shows its own Team who works at the bench of a Field Laboratory.</summary>
public sealed partial class LaboratoryVisuals : KnowHowVisuals
{
    [Export] private Node3D[] _places = [];

    private CrewFigures _crew = null!;

    public int ShownCrew => _crew.Count;

    public override void _Ready()
    {
        _crew = new CrewFigures(_places);
        base._Ready();
    }

    protected override void Show(BuildingView building) => _crew.Show(building, Match?.Config);
}
