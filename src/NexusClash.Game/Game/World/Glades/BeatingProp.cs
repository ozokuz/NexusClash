using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Glades;

/// <summary>What stands in the middle of a Glade and beats like a heart until the Glade is over.</summary>
public sealed partial class BeatingProp : GladeProp
{
    [Export] private Node3D _heart = null!;

    /// <summary>How long one beat takes, in seconds.</summary>
    [Export] private float _beat = 1.6f;

    /// <summary>By how much it swells.</summary>
    [Export] private float _swell = 0.12f;

    private float _time;

    public override void Show(GladeView glade, MatchController match) => SetProcess(glade.Content is not { IsOver: true });

    public override void _Process(double delta)
    {
        _time = (_time + ((float)delta / _beat)) % 1f;
        _heart.Scale = Vector3.One * (1f + (_swell * Mathf.Exp(-6f * _time)));
    }
}
