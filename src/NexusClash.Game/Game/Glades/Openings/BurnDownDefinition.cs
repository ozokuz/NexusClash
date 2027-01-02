using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Openings;

namespace NexusClash.Glades.Openings;

/// <summary>Burns the whole Cover. <see cref="BurnDown"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BurnDownDefinition : GladeOpeningDefinition
{
    /// <summary>How long it takes to set it on fire, in seconds.</summary>
    [Export] public int LightSeconds { get; set; }

    /// <summary>How long it burns then, in seconds.</summary>
    [Export] public int BurnSeconds { get; set; }

    /// <summary>What Choices inside still give afterwards, in thousandths.</summary>
    [Export] public int LeavesPerMille { get; set; }

    public override GladeOpening ToRecord() => new BurnDown(LightSeconds, BurnSeconds, LeavesPerMille) { Id = OpeningId, Price = Price, HoldsOpen = HoldsOpen };
}
