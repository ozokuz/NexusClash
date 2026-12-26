using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Glades;

/// <summary>The star on its chains: it turns, one more chain breaks with each third of its time, and it is cold or gone once somebody answered.</summary>
public sealed partial class ChainedStarProp : GladeProp
{
    [Export] private Node3D _model = null!;
    [Export] private Node3D _cold = null!;
    [Export] private Light3D _light = null!;

    /// <summary>After which Choice a cold stone is left.</summary>
    [Export] private string _coldChoice = string.Empty;

    /// <summary>How long it hangs on its chains, in seconds; 0 when they are as they were found.</summary>
    [Export] private float _seconds;

    private const int Chains = 4;

    public override void Show(GladeView glade, MatchController match)
    {
        bool isCold = glade.Content?.Answers.Any(answer => answer.Choice.Value == _coldChoice) == true;
        bool burns = glade.Content is { IsOver: false, HasClockRun: false } && !isCold;
        SetProcess(burns);
        _cold.Visible = isCold;
        _light.Visible = burns;
        _model.GetNode<Node3D>("Star").Visible = burns;
        _model.GetNode<Node3D>("Rings").Visible = burns;
        float gone = _seconds > 0f && glade.Content?.SecondsLeft is float left ? 1f - (left / _seconds) : 0f;
        int loose = burns ? 1 + Mathf.Clamp((int)(gone * (Chains - 1)), 0, Chains - 1) : Chains;
        for (int i = 1; i <= Chains; i++)
        {
            Node3D anchor = _model.GetNode<Node3D>($"Anchor{i}");
            anchor.GetNode<Node3D>("Chain").Visible = i <= Chains - loose;
            anchor.GetNode<Node3D>("Loose").Visible = i > Chains - loose;
        }
    }

    public override void _Process(double delta)
    {
        _model.GetNode<Node3D>("Star").RotateY((float)delta * 0.4f);
        _model.GetNode<Node3D>("Rings").RotateY((float)delta * -0.15f);
    }
}
