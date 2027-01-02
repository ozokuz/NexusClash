using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Openings;

namespace NexusClash.Glades.Openings;

/// <summary>Blows a whole lane at once. <see cref="BlastLane"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BlastLaneDefinition : GladeOpeningDefinition
{
    /// <summary>How long the charge takes, in seconds.</summary>
    [Export] public int FuseSeconds { get; set; }

    /// <summary>True for what melts, shores up or lights a lane: nobody hears that.</summary>
    [Export] public bool IsSilent { get; set; }

    public override GladeOpening ToRecord() => new BlastLane(FuseSeconds) { Id = OpeningId, Price = Price, HoldsOpen = HoldsOpen, IsSilent = IsSilent };
}
