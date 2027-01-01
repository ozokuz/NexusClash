using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Every building that makes something burns this on top of what it needs anyway.</summary>
[GlobalClass]
public sealed partial class BurnMoreDefinition : CardEffectDefinition
{
    /// <summary>The id of the Good.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    /// <summary>How much of it for each batch.</summary>
    [Export] public int Amount { get; set; } = 1;

    public override CardEffect ToRecord() => new BurnMore(new DefinitionId(Good), Amount);
}
