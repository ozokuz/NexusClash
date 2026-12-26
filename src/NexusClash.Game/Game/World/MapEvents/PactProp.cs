using System;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>The great bell of the Pact with a post and a rope for each Side. Whoever sells pulls their rope, and the bell swings.</summary>
public sealed partial class PactProp : MapEventProp
{
    [Export] private Node3D _bell = null!;
    [Export] private Node3D[] _posts = [];
    [Export] private Node3D[] _ropes = [];

    /// <summary>How far and how fast the bell swings when it rings, in degrees and seconds.</summary>
    [Export] private float _swing = 28f;
    [Export] private float _swingSeconds = 1.1f;
    [Export] private float _ringSeconds = 7f;

    /// <summary>How far the rope of whoever sold is pulled down.</summary>
    [Export] private float _pull = 0.35f;

    private MatchController? _match;
    private SideId[] _sides = [];
    private float _rings = -1f;

    public override void Show(MapEventView mapEvent, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(match);
        _match = match;
        if (_sides.Length > 0)
        {
            return;
        }

        _sides = [.. match.LastView!.Sides.Select(side => side.Side)];
        for (int i = 0; i < _posts.Length; i++)
        {
            _posts[i].Visible = i < _sides.Length;
            foreach (MeshInstance3D part in i < _sides.Length ? _posts[i].FindChildren("*SideColor*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>() : [])
            {
                part.MaterialOverride = SidePaletteResource.Default.Of(_sides[i]).BuildingMaterial;
            }
        }
    }

    public override void Leave()
    {
        if (_match?.LastView?.Events?.Last?.Contest is not KeepSilentView { Sellers.Count: > 0 } view)
        {
            base.Leave();
            return;
        }

        _rings = 0f;
        for (int i = 0; i < Math.Min(_posts.Length, _sides.Length); i++)
        {
            if (view.Sellers.Contains(_sides[i]))
            {
                _ropes[i].Position += Vector3.Down * _pull;
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_rings < 0f)
        {
            return;
        }

        _rings += (float)delta;
        _bell.RotationDegrees = new Vector3(0f, 0f, _swing * (1f - (_rings / _ringSeconds)) * Mathf.Sin(_rings * Mathf.Tau / _swingSeconds));
        if (_rings >= _ringSeconds)
        {
            QueueFree();
        }
    }
}
