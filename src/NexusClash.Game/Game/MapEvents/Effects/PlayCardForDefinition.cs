using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Cards;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;

namespace NexusClash.MapEvents.Effects;

/// <summary>Plays a card on what it is for. <see cref="PlayCardFor"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class PlayCardForDefinition : EventEffectDefinition
{
    [Export] public CardDefinition? Card { get; set; }
    [Export] public Whose Whose { get; set; }
    [Export] public string Good { get; set; } = string.Empty;

    public override IEnumerable<CardDefinition> Cards => Card == null ? [] : [Card];

    public override EventEffect ToRecord() => new PlayCardFor(Card?.ToRecord() ?? throw new InvalidOperationException("An effect of a Glade has no Card."), Whose, Good.Length > 0 ? new DefinitionId(Good) : null);
}
