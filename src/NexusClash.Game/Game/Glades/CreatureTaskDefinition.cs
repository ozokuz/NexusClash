using Godot;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades;

/// <summary>Editor-authored thing a creature of a Glade does. <see cref="CreatureTask"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class CreatureTaskDefinition : Resource
{
    [Export] public CreatureTaskKind Kind { get; set; }

    /// <summary>Where it goes on a Visit, and whose place that is.</summary>
    [Export] public GladePoint At { get; set; }
    [Export] public Whose Whose { get; set; } = Whose.Nearest;

    /// <summary>In metres: how near one may come, how far it walks about, or how far round it buildings stand still.</summary>
    [Export] public float Radius { get; set; }

    /// <summary>How far from its post it follows whoever it fights, in metres.</summary>
    [Export] public float Reach { get; set; }

    /// <summary>How long it stays, or strikes a building before it has back what lies there.</summary>
    [Export] public int Seconds { get; set; }

    /// <summary>On when it goes back into its Glade after a Visit.</summary>
    [Export] public bool ComesBack { get; set; }

    /// <summary>On for a guard that lets the Team of who answered be.</summary>
    [Export] public bool SparesWinner { get; set; }

    public CreatureTask ToRecord() => new(Kind)
    {
        At = At,
        Whose = Whose,
        Radius = Radius,
        Reach = Reach,
        Seconds = Seconds,
        ComesBack = ComesBack,
        SparesWinner = SparesWinner,
    };
}
