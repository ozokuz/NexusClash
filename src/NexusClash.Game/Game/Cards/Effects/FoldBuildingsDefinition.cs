using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side may move its buildings.</summary>
[GlobalClass]
public sealed partial class FoldBuildingsDefinition : CardEffectDefinition
{
    /// <summary>How long that takes, in seconds.</summary>
    [Export] public int Seconds { get; set; }

    public override CardEffect ToRecord() => new FoldBuildings(Seconds);
}
