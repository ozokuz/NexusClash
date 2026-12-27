using System;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Glades;

/// <summary>The stone clock of Where It Is Later: its hands turn much too fast until somebody stops it.</summary>
public sealed partial class LaterClockProp : GladeProp
{
    [Export] private Node3D[] _turning = [];

    /// <summary>How fast each of them turns, in degrees a second.</summary>
    [Export] private float[] _speeds = [];
    [Export] private string _stopChoice = string.Empty;

    /// <summary>What can be seen through it while it runs.</summary>
    [Export] private Node3D _time = null!;

    public override void Show(GladeView glade, MatchController match)
    {
        bool runs = glade.Content?.Answers.Any(answer => answer.Choice.Value == _stopChoice) != true;
        SetProcess(runs);
        _time.Visible = runs;
    }

    public override void _Process(double delta)
    {
        for (int i = 0; i < Math.Min(_turning.Length, _speeds.Length); i++)
        {
            _turning[i].RotateZ(-Mathf.DegToRad(_speeds[i]) * (float)delta);
        }
    }
}
