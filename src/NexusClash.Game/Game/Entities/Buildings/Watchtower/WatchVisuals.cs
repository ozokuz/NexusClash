using System.Linq;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.Watchtower;

/// <summary>A Watchtower has somebody on top while it is manned, shines with its lamp lit, and swings its bell for those it warns.</summary>
public sealed partial class WatchVisuals : PostVisuals
{
    private const float RingSeconds = 4f;

    [Export] private Node3D _model = null!;
    [Export] private Node3D _bell = null!;
    [Export] private Node3D _lookout = null!;

    /// <summary>The light that everybody sees from far, off until the lamp is lit.</summary>
    [Export] private Light3D _light = null!;
    [Export] private Material _darkLamp = null!;

    private Node3D? _figure;
    private EntityId _id = EntityId.None;
    private bool? _isLit;
    private double _ringsFor;
    private MatchController? _heard;

    public bool HasLookout => _figure != null;
    public bool IsLit => _isLit == true;
    public bool IsRinging => _ringsFor > 0d;

    public override void _Ready()
    {
        base._Ready();
        _heard = Match;
        if (_heard != null)
        {
            _heard.EnemySightedSeen += Ring;
        }
    }

    public override void _ExitTree()
    {
        if (_heard != null && IsInstanceValid(_heard))
        {
            _heard.EnemySightedSeen -= Ring;
        }

        _heard = null;
        base._ExitTree();
    }

    protected override void Show(PostView post, BuildingView building, MatchView view)
    {
        _id = building.Id;
        if (post.IsLampLit != _isLit)
        {
            _isLit = post.IsLampLit;
            _light.Visible = post.IsLampLit;
            WeatherVisuals.Light(_model, post.IsLampLit, _darkLamp);
        }

        if (post.IsManned == HasLookout)
        {
            return;
        }

        _figure?.QueueFree();
        _figure = post.IsManned && WorkerOf(building) is UnitDefinition worker ? Unit.MakeFigure(worker, building.Side) : null;
        if (_figure != null)
        {
            _lookout.AddChild(_figure);
        }
    }

    public override void _Process(double delta)
    {
        if (_ringsFor > 0d)
        {
            _ringsFor = Mathf.Max(0d, _ringsFor - delta);
            _bell.RotationDegrees = _bell.RotationDegrees with { X = _ringsFor > 0d ? 28f * Mathf.Sin((float)_ringsFor * 9f) : 0f };
        }
    }

    private void Ring(EnemySighted sighted)
    {
        if (sighted.Watchtower == _id)
        {
            _ringsFor = RingSeconds;
        }
    }

    /// <summary>Its Faction's Worker: a rival doesn't learn who is up there.</summary>
    private UnitDefinition? WorkerOf(BuildingView building) =>
        Match?.Config?.UnitsOf(building.Side) is { } units && units.FirstOrDefault(unit => unit.CanGather) is UnitDefinition worker ? worker : null;
}
