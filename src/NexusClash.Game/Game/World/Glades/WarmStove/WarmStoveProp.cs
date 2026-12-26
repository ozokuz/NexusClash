using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Glades.WarmStove;

/// <summary>The house of Old Pell: warm with its smoke, cold once he is gone, or without its roof when somebody took it apart. Authored in warm_stove_prop.tscn.</summary>
public sealed partial class WarmStoveProp : GladeProp
{
    /// <summary>The Choice that takes it apart.</summary>
    [Export] private string _stripChoice = "strip";

    /// <summary>What is gone then.</summary>
    [Export] private Node3D[] _loose = [];

    /// <summary>What shows that somebody is at home.</summary>
    [Export] private Node3D[] _signsOfLife = [];

    public bool IsStripped { get; private set; }

    public bool IsWarm { get; private set; } = true;

    public override void Show(GladeView glade, MatchController match)
    {
        if (glade.Content is not GladeContentView content)
        {
            return;
        }

        IsStripped = content.Answers.Any(answer => answer.Choice.Value == _stripChoice);
        IsWarm = !IsStripped && !content.HasClockRun;
        foreach (Node3D part in _loose)
        {
            part.Visible = !IsStripped;
        }

        foreach (Node3D part in _signsOfLife)
        {
            part.Visible = IsWarm;
        }
    }
}
