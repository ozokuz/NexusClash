using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>The Long Barge at its jetty: each hold has the colour of what it wants and fills with crates of whoever brought them. When its time is up it glides away.</summary>
public sealed partial class LongBargeProp : MapEventProp
{
    [Export] private Node3D _ship = null!;
    [Export] private Node3D[] _holds = [];
    /// <summary>What shows the wanted Good at each of the holds.</summary>
    [Export] private Node3D[] _signs = [];
    [Export] private StandardMaterial3D _tint = null!;
    [Export] private Vector3 _way = new(26f, 0f, 0f);
    [Export] private float _leaveSeconds = 5f;

    private readonly Dictionary<Color, StandardMaterial3D> _tints = [];
    private ValueList<HoldView> _shown = [];

    /// <summary>How many crates lie in the hold with this number.</summary>
    public int CratesIn(int hold) => CratesOf(_holds[hold]).Count(crate => crate.Visible);

    public override void Show(MapEventView mapEvent, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(mapEvent);
        ArgumentNullException.ThrowIfNull(match);
        if (mapEvent.Contest is not FillHoldsView { Holds: var holds } || holds == _shown)
        {
            return;
        }

        _shown = holds;
        for (int i = 0; i < _holds.Length; i++)
        {
            _holds[i].Visible = i < holds.Count;
            if (i < holds.Count)
            {
                Color colour = match.Config.GetGoodDefinition(holds[i].Good)?.BarColor ?? Colors.White;
                Tint(_signs[i], colour);
                ShowHold(_holds[i], holds[i], colour);
            }
        }
    }

    public override EventWork? WorkAt(Vector3 point)
    {
        int nearest = -1;
        for (int i = 0; i < Math.Min(_holds.Length, _shown.Count); i++)
        {
            if (_shown[i].Count < _shown[i].Room && (nearest < 0 || Mathf.Abs(_holds[i].GlobalPosition.X - point.X) < Mathf.Abs(_holds[nearest].GlobalPosition.X - point.X)))
            {
                nearest = i;
            }
        }

        return nearest < 0 ? null : new BringWork(_shown[nearest].Good);
    }

    public override void Leave()
    {
        Tween tween = CreateTween();
        tween.TweenProperty(_ship, "position", _ship.Position + _way, _leaveSeconds).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        tween.TweenCallback(Callable.From(QueueFree));
    }

    private void ShowHold(Node3D node, HoldView hold, Color colour)
    {
        List<Node3D> crates = CratesOf(node);
        for (int i = 0; i < crates.Count; i++)
        {
            // The model has fewer crates than the hold has room: each stands for its share.
            int from = i * hold.Room / crates.Count;
            crates[i].Visible = hold.Count > from;
            if (!crates[i].Visible)
            {
                continue;
            }

            Tint(crates[i], colour);
            Material? side = SidePaletteResource.Default.Of(BringerOf(hold, from)).BuildingMaterial;
            foreach (MeshInstance3D part in crates[i].FindChildren("*SideColor*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>())
            {
                part.MaterialOverride = side;
            }
        }
    }

    private static List<Node3D> CratesOf(Node3D hold) => [.. hold.GetChildren().OfType<Node3D>().Where(child => $"{child.Name}".StartsWith("Crate", StringComparison.Ordinal))];

    /// <summary>Who brought the crate with this number, from 0.</summary>
    private static Simulation.SideId BringerOf(HoldView hold, int number)
    {
        foreach (CratesOf crates in hold.Crates)
        {
            if (number < crates.Count)
            {
                return crates.Side;
            }

            number -= crates.Count;
        }

        return Simulation.SideId.Neutral;
    }

    private void Tint(Node model, Color colour)
    {
        if (model.FindChild("Goods", recursive: true, owned: false) is not MeshInstance3D goods)
        {
            return;
        }

        if (!_tints.TryGetValue(colour, out StandardMaterial3D? tint))
        {
            tint = (StandardMaterial3D)_tint.Duplicate();
            tint.AlbedoColor = colour;
            _tints.Add(colour, tint);
        }

        goods.MaterialOverride = tint;
    }
}
