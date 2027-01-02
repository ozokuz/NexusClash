using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Openings;

namespace NexusClash.Glades.Openings;

/// <summary>Opens the gate in the Cover. <see cref="OpenGate"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class OpenGateDefinition : GladeOpeningDefinition
{
    /// <summary>How long one Worker takes, in seconds.</summary>
    [Export] public int Seconds { get; set; }

    public override GladeOpening ToRecord() => new OpenGate(Seconds) { Id = OpeningId, Price = Price, HoldsOpen = HoldsOpen };
}
