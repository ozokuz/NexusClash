using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Wounded;

/// <summary>One of the wounded, authored in wounded_visual.tscn: on the ground where it fell, or on a stretcher that whoever carries it drags along. It can be clicked.</summary>
public sealed partial class WoundedVisual : Node3D
{
    [Export] private Node3D _stretcher = null!;
    [Export] private Node3D _patientPoint = null!;
    [Export] private Node3D _ground = null!;

    /// <summary>How long it still lives, above it, for its own Team.</summary>
    [Export] private Label3D _countdown = null!;

    /// <summary>How far behind whoever carries it the middle of the stretcher is, in metres.</summary>
    [Export] private float _behind = 1.25f;

    private Node3D? _figure;

    public WoundedView? View { get; private set; }

    public bool IsOnStretcher => _stretcher.Visible;

    public string CountdownText => _countdown.Visible ? _countdown.Text : string.Empty;

    /// <param name="carrier">Who carries it, where the viewer sees that one.</param>
    public void ShowView(WoundedView wounded, Unit? carrier, bool isFriend, UnitCatalog units)
    {
        View = wounded;
        bool isCarried = !wounded.Carrier.IsNone;
        if (_figure == null && units.Find(wounded.Definition) is UnitDefinition definition)
        {
            _figure = Unit.MakeFigure(definition, wounded.Side);
            _ground.AddChild(_figure);
        }

        if (_figure != null && isCarried != IsOnStretcher)
        {
            _figure.Reparent(isCarried ? _patientPoint : _ground, keepGlobalTransform: false);
        }

        _stretcher.Visible = isCarried;
        _countdown.Visible = isFriend && !isCarried;
        if (_countdown.Visible)
        {
            UpdateCountdown(wounded.SecondsLeft);
        }

        float yaw = carrier?.GlobalRotation.Y ?? wounded.Yaw;
        Rotation = new Vector3(0f, yaw, 0f);
        Vector3 behind = isCarried ? Vector3.Back.Rotated(Vector3.Up, yaw) * _behind : Vector3.Zero;
        GlobalPosition = carrier != null ? carrier.GlobalPosition - behind : wounded.Position.ToGodot();
    }

    private void UpdateCountdown(int seconds)
    {
        string text = $"{seconds} s";
        if (_countdown.Text != text)
        {
            _countdown.Text = text;
        }
    }
}
