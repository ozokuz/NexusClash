using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The sender reads everything the card's Side has written down.</summary>
[GlobalClass]
public sealed partial class ReadBooksDefinition : CardEffectDefinition
{
    public override CardEffect ToRecord() => new ReadBooks();
}
