using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Glades;

/// <summary>The star on its chains: it turns, one more chain breaks with each third of its time, and it is cold or gone once somebody answered.</summary>
public sealed partial class ChainedStarProp : GladeProp
{
    [Export] private Node3D _star = null!;
    [Export] private Node3D _rings = null!;

    /// <summary>The chains as they hold, in the order in which they break, the last first.</summary>
    [Export] private Node3D[] _holding = [];

    /// <summary>The same ones broken.</summary>
    [Export] private Node3D[] _broken = [];
    [Export] private Node3D _cold = null!;
    [Export] private Light3D _light = null!;

    /// <summary>After which Choice a cold stone is left.</summary>
    [Export] private string _coldChoice = string.Empty;

    /// <summary>How long it hangs on its chains, in seconds; 0 when they are as they were found.</summary>
    [Export] private float _seconds;

    public override void Show(GladeView glade, MatchController match)
    {
        bool isCold = glade.Content?.Answers.Any(answer => answer.Choice.Value == _coldChoice) == true;
        bool burns = glade.Content is { IsOver: false, HasClockRun: false } && !isCold;
        SetProcess(burns);
        _cold.Visible = isCold;
        _light.Visible = burns;
        _star.Visible = burns;
        _rings.Visible = burns;
        float gone = _seconds > 0f && glade.Content?.SecondsLeft is float left ? 1f - (left / _seconds) : 0f;
        int chains = _holding.Length;
        int loose = burns ? 1 + Mathf.Clamp((int)(gone * (chains - 1)), 0, chains - 1) : chains;
        for (int i = 0; i < chains; i++)
        {
            _holding[i].Visible = i < chains - loose;
            _broken[i].Visible = i >= chains - loose;
        }
    }

    public override void _Process(double delta)
    {
        _star.RotateY((float)delta * 0.4f);
        _rings.RotateY((float)delta * -0.15f);
    }
}
