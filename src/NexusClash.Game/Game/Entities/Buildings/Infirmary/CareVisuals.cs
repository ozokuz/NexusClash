using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.Infirmary;

/// <summary>An Infirmary or a Service Bay lights its lamp while somebody works there, and shows its own Team the patients in the beds that stand by the windows.</summary>
public sealed partial class CareVisuals : PostVisuals
{
    [Export] private Node3D _model = null!;
    [Export] private Material _darkLamp = null!;

    /// <summary>The beds one sees into; whoever lies in another is indoors.</summary>
    [Export] private Node3D[] _beds = [];

    /// <summary>How a patient lies in one of them, in degrees; upright for a Robot in its bay.</summary>
    [Export] private Vector3 _lying;

    private readonly List<(EntityId Unit, Node3D Figure)> _patients = [];
    private bool? _isLit;

    /// <summary>How many patients show.</summary>
    public int ShownPatients => _patients.Count;

    public bool IsLit => _isLit == true;

    protected override void Show(PostView post, BuildingView building, MatchView view)
    {
        if (post.IsManned != _isLit)
        {
            _isLit = post.IsManned;
            WeatherVisuals.Light(_model, post.IsManned, _darkLamp);
        }

        ShowPatients(building);
    }

    private void ShowPatients(BuildingView building)
    {
        ValueList<InsideUnitView> inside = building.Detail?.Interior?.Units ?? [];
        for (int i = _patients.Count - 1; i >= 0; i--)
        {
            bool isStillHere = false;
            foreach (InsideUnitView unit in inside)
            {
                isStillHere |= unit.Id == _patients[i].Unit && unit.HurtSeconds != null;
            }

            if (!isStillHere)
            {
                _patients[i].Figure.QueueFree();
                _patients.RemoveAt(i);
            }
        }

        foreach (InsideUnitView unit in inside)
        {
            if (unit.HurtSeconds == null || _patients.Count >= _beds.Length || _patients.Exists(patient => patient.Unit == unit.Id)
                || (Match?.Config?.Units ?? UnitCatalog.Default).Find(unit.Definition) is not UnitDefinition definition || FreeBed() is not Node3D bed)
            {
                continue;
            }

            Node3D figure = Unit.MakeFigure(definition, building.Side);
            figure.RotationDegrees = _lying;
            bed.AddChild(figure);
            _patients.Add((unit.Id, figure));
        }
    }

    private Node3D? FreeBed()
    {
        foreach (Node3D bed in _beds)
        {
            if (!_patients.Exists(patient => patient.Figure.GetParent() == bed))
            {
                return bed;
            }
        }

        return null;
    }
}
