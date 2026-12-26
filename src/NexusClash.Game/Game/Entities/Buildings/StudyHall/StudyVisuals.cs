using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.StudyHall;

/// <summary>A Study Hall lights its lamp while something is studied there, shows its own Team who sits at the desks, and swings its bell when its Side has learned something.</summary>
public sealed partial class StudyVisuals : Node
{
    private const float RingSeconds = 5f;

    [Export] private Node3D _model = null!;
    [Export] private Node3D _bell = null!;
    [Export] private Material _darkLamp = null!;
    [Export] private Node3D[] _desks = [];

    private readonly List<Node3D> _readers = [];
    private Building? _building;
    private MatchController? _match;
    private bool? _isLit;
    private double _ringsFor;

    public bool IsLit => _isLit == true;
    public bool IsRinging => _ringsFor > 0d;
    public int ShownReaders => _readers.Count;

    public override void _Ready()
    {
        _building = GetParentOrNull<Building>();
        _match = _building == null ? null : MatchController.FindFor(this);
        if (_match != null)
        {
            _match.ViewUpdated += Follow;
            _match.ResearchNews += Hear;
        }
    }

    public override void _ExitTree()
    {
        if (_match != null && IsInstanceValid(_match))
        {
            _match.ViewUpdated -= Follow;
            _match.ResearchNews -= Hear;
        }

        _match = null;
    }

    public override void _Process(double delta)
    {
        if (_ringsFor > 0d)
        {
            _ringsFor = Mathf.Max(0d, _ringsFor - delta);
            _bell.RotationDegrees = _bell.RotationDegrees with { X = _ringsFor > 0d ? 28f * Mathf.Sin((float)_ringsFor * 9f) : 0f };
        }
    }

    private void Follow(MatchView view)
    {
        if (_building?.Shown is not BuildingView shown)
        {
            return;
        }

        bool isLit = shown.Conditions.HasFlag(BuildingConditionFlags.Studies);
        if (isLit != _isLit)
        {
            _isLit = isLit;
            WeatherVisuals.Light(_model, isLit, _darkLamp);
        }

        ShowReaders(shown);
    }

    /// <summary>Seats as many as there are desks for; a rival sees only the lamp.</summary>
    private void ShowReaders(BuildingView building)
    {
        int count = Mathf.Min(_desks.Length, building.Detail?.Interior?.Units.Count ?? 0);
        while (_readers.Count > count)
        {
            _readers[^1].QueueFree();
            _readers.RemoveAt(_readers.Count - 1);
        }

        while (_readers.Count < count && FigureOf(building.Detail!.Interior!.Units[_readers.Count]) is UnitDefinition unit)
        {
            Node3D figure = Unit.MakeFigure(unit, building.Side);
            _desks[_readers.Count].AddChild(figure);
            _readers.Add(figure);
        }
    }

    private UnitDefinition? FigureOf(InsideUnitView unit) => _match?.Config?.Units.Find(unit.Definition);

    private void Hear(TickEvent news)
    {
        if (news is TechnologyFinished && news.Side == _building?.Side)
        {
            _ringsFor = RingSeconds;
        }
    }
}
