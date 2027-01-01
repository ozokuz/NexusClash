using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;
using NexusClash.World.Environments;

namespace NexusClash.World.Arrivals;

/// <summary>The edge of the ground something will fall on, with a pale shape of it inside and its name and time above, authored in coming_deposit_ring.tscn.</summary>
public sealed partial class ComingDepositRing : Node3D
{
    /// <summary>The four edges, each one metre long as authored: two along X, then two along Z.</summary>
    [Export] private Node3D[] _edges = [];
    [Export] private Node3D _shape = null!;
    [Export] private Label3D _label = null!;

    /// <summary>How much of the shape is left out, so that nobody takes it for something that stands there.</summary>
    [Export] private float _paleness = 0.6f;

    /// <summary>What the label says now.</summary>
    public string Text => _label.Text;

    public void Begin(ComingDepositView coming, FillDefinition? fill, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(coming);
        ArgumentNullException.ThrowIfNull(match);
        Position = match.OnGround(coming.Place.ToGodot());
        (float halfX, float halfZ) = (coming.Footprint.X * 0.5f, coming.Footprint.Y * 0.5f);
        for (int i = 0; i < _edges.Length; i++)
        {
            bool alongX = i < 2;
            float side = i % 2 == 0 ? -1f : 1f;
            _edges[i].Position = alongX ? new Vector3(0f, _edges[i].Position.Y, side * halfZ) : new Vector3(side * halfX, _edges[i].Position.Y, 0f);
            _edges[i].Scale = alongX ? new Vector3(coming.Footprint.X, 1f, 1f) : new Vector3(1f, 1f, coming.Footprint.Y);
        }

        if (fill is { Models: [{ Model: PackedScene model } look, ..] })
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
    }
}
