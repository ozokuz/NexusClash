using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side may tie two buildings together with one crew.</summary>
[GlobalClass]
public sealed partial class ShareCrewsDefinition : CardEffectDefinition
{
    /// <summary>How far apart the two may stand, edge to edge, in cells.</summary>
    [Export] public int ReachCells { get; set; }

    /// <summary>How long the crew has nothing to do before it walks over.</summary>
    [Export] public int WaitSeconds { get; set; }

    public override CardEffect ToRecord() => new ShareCrews(ReachCells, WaitSeconds);
}
