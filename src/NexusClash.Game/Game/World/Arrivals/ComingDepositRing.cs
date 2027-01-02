using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;
using NexusClash.World.Environments;

namespace NexusClash.World.Arrivals;

/// <summary>The edge of the ground something will fall on, with a sign of it inside and its name and time above, and the piece itself as it comes down, authored in coming_deposit_ring.tscn.</summary>
public sealed partial class ComingDepositRing : Node3D
{
    /// <summary>The four edges, each one metre long as authored: two along X, then two along Z.</summary>
    [Export] private Node3D[] _edges = [];

    /// <summary>The four corners, as authored the one at the least X and Z, each turned a quarter further.</summary>
    [Export] private Node3D[] _corners = [];
    [Export] private Node3D _shape = null!;
    [Export] private Label3D _label = null!;

    /// <summary>How much of the shape is left out, so that nobody takes it for something that stands there.</summary>
    [Export] private float _paleness = 0.6f;

    /// <summary>What comes down, as large as for a ring of <see cref="_fallSize"/> metres, how long it takes and from how far away.</summary>
    [ExportGroup("Fall")]
    [Export] private Node3D _fall = null!;
    [Export] private float _fallSize = 3f;
    [Export] private float _fallSeconds = 2.2f;
    [Export] private Vector3 _fallFrom = new(26f, 30f, -14f);

    private float _secondsLeft = float.PositiveInfinity;

    /// <summary>How far it reaches from its middle, in metres.</summary>
    public float Reach { get; private set; }

    /// <summary>True from when it is seen on its way down.</summary>
    public bool IsFalling => _fall.Visible;

    /// <summary>True when it hits the ground with the next tick or two.</summary>
    public bool IsAboutToLand => _secondsLeft < 0.15f;

    /// <summary>What the label says now.</summary>
    public string Text => _label.Text;

    public void Begin(ComingDepositView coming, FillDefinition? fill, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(coming);
        ArgumentNullException.ThrowIfNull(match);
        Position = match.OnGround(coming.Place.ToGodot());
        (float halfX, float halfZ) = (coming.Footprint.X * 0.5f, coming.Footprint.Y * 0.5f);
        Reach = Mathf.Max(halfX, halfZ);
        _fall.Visible = false;
        _fall.Scale = Vector3.One * (2f * Reach / _fallSize);
        for (int i = 0; i < _edges.Length; i++)
        {
            bool alongX = i < 2;
            float side = i % 2 == 0 ? -1f : 1f;
            _edges[i].Position = alongX ? new Vector3(0f, _edges[i].Position.Y, side * halfZ) : new Vector3(side * halfX, _edges[i].Position.Y, 0f);
            _edges[i].Scale = alongX ? new Vector3(coming.Footprint.X, 1f, 1f) : new Vector3(1f, 1f, coming.Footprint.Y);
        }

        for (int i = 0; i < _corners.Length; i++)
        {
            _corners[i].Position = new Vector3(i is 0 or 1 ? -halfX : halfX, _corners[i].Position.Y, i is 0 or 3 ? -halfZ : halfZ);
        }

        if (fill?.Mark is PackedScene mark)
        {
            Node3D sign = mark.Instantiate<Node3D>();
            _shape.AddChild(sign);
            sign.Scale = new Vector3(coming.Footprint.X, 1f, coming.Footprint.Y);
        }
        else if (fill is { Models: [{ Model: PackedScene model } look, ..] })
        {
            Node3D shape = model.Instantiate<Node3D>();
            _shape.AddChild(shape);
            shape.Scale *= look.Scale;
            foreach (Node each in shape.FindChildren("*", nameof(GeometryInstance3D), owned: false))
            {
                ((GeometryInstance3D)each).Transparency = _paleness;
                ((GeometryInstance3D)each).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            }

            if (shape is GeometryInstance3D whole)
            {
                whole.Transparency = _paleness;
            }
        }
    }

    public void ShowView(ComingDepositView coming, FillDefinition? fill)
    {
        ArgumentNullException.ThrowIfNull(coming);
        string owner = coming.Owner is { } side ? $"\n{SideNames.Of(side)}" : string.Empty;
        string when = coming.SecondsLeft is float seconds ? TickerText.Span(Mathf.CeilToInt(seconds)) : coming.IsForSale ? "For sale" : "To be sold";
        _label.Text = $"{fill?.DisplayName}\n{when}{owner}";
        _secondsLeft = coming.SecondsLeft ?? float.PositiveInfinity;
        if (!_fall.Visible && _secondsLeft <= _fallSeconds)
        {
            _fall.Visible = true;
            _fall.Position = _fallFrom * (_secondsLeft / _fallSeconds);
        }
    }

    public override void _Process(double delta)
    {
        if (_fall.Visible)
        {
            // Views come once a tick; between them it keeps moving.
            _fall.Position = _fall.Position.Lerp(_fallFrom * (_secondsLeft / _fallSeconds), 1f - Mathf.Exp(-25f * (float)delta));
        }
    }
}
