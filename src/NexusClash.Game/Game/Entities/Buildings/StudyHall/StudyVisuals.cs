using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.StudyHall;

/// <summary>A Study Hall lights its lamp while something is studied there, shows its own Team who sits at the desks, and swings its bell when its Side has learned something. A great one is another model.</summary>
public sealed partial class StudyVisuals : Node
{
    private const float RingSeconds = 5f;

    [Export] private Node3D _model = null!;
    [Export] private Node3D _bell = null!;
    [Export] private Material _darkLamp = null!;
    [Export] private Node3D[] _desks = [];

    [Export] private Node3D _greatModel = null!;
    [Export] private Node3D _hands = null!;
    [Export] private Node3D _greatBellPoint = null!;
    [Export] private Node3D _greatBarPoint = null!;

    /// <summary>Where the health bar hangs.</summary>
    [Export] private Node3D _bar = null!;

    /// <summary>How fast the clock goes while they study, in degrees a second.</summary>
    [Export] private float _clockSpeed = 24f;

    private CrewFigures _readers = null!;
    private Vector3 _bellRest;
    private Vector3 _barRest;
    private Building? _building;
    private MatchController? _match;
    private bool? _isLit;
    private double _ringsFor;

    public bool IsLit => _isLit == true;
    public bool IsGreat { get; private set; }
    public bool IsRinging => _ringsFor > 0d;
    public int ShownReaders => _readers.Count;

    public override void _Ready()
    {
        _readers = new CrewFigures(_desks);
        (_bellRest, _barRest) = (_bell.Position, _bar.Position);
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
        if (IsGreat && IsLit)
        {
            _hands.RotateZ(-Mathf.DegToRad(_clockSpeed) * (float)delta);
        }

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
            WeatherVisuals.Light(_greatModel, isLit, _darkLamp);
        }

        bool isGreat = shown.Upgrade is { Kind: UpgradeKind.Bigger, IsClosed: false };
        if (isGreat != IsGreat)
        {
            ShowGreat(isGreat);
        }

        _readers.Show(shown, _match?.Config, work: !isGreat);
    }

    /// <summary>The great hall is another model with its bell and its clock higher up, and people study behind its walls.</summary>
    private void ShowGreat(bool isGreat)
    {
        IsGreat = isGreat;
        (_model.Visible, _greatModel.Visible, _hands.Visible) = (!isGreat, isGreat, isGreat);
        _bell.Position = isGreat ? _greatBellPoint.Position : _bellRest;
        _bar.Position = isGreat ? _greatBarPoint.Position : _barRest;
    }

    private void Hear(TickEvent news)
    {
        if (news is TechnologyFinished && news.Side == _building?.Side)
        {
            _ringsFor = RingSeconds;
        }
    }
}
