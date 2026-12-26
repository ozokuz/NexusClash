using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Buildings of the Side make something beside the rest.</summary>
[GlobalClass]
public sealed partial class AddByProductDefinition : CardEffectDefinition
{
    /// <summary>The id of the building.</summary>
    [Export] public string Building { get; set; } = string.Empty;

    /// <summary>The id of the Good it makes as well.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    /// <summary>How much of it in each batch.</summary>
    [Export] public int Amount { get; set; } = 1;

    public override CardEffect ToRecord() => new AddByProduct(new DefinitionId(Building), new DefinitionId(Good), Amount);
}
