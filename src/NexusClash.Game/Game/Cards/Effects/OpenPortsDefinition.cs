using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side can make a Market Post of its own a port for all.</summary>
[GlobalClass]
public sealed partial class OpenPortsDefinition : CardEffectDefinition
{
    /// <summary>The radius of the circle where nobody does harm, in metres from the middle of the Market Post.</summary>
    [Export] public float Reach { get; set; }

    /// <summary>What part of what others trade there stays with its owner.</summary>
    [Export] public int KeepsPercent { get; set; }

    /// <summary>How long nobody must have hit the Market Post before it can open.</summary>
    [Export] public int QuietSeconds { get; set; }

    public override CardEffect ToRecord() => new OpenPorts(Reach, KeepsPercent, QuietSeconds);
}
