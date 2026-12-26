using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Cards;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Gives a card on whoever came first, for the Good it won with.</summary>
[GlobalClass]
public sealed partial class GiveMedalDefinition : EventEffectDefinition
{
    [Export] public CardDefinition? Card { get; set; }

    public override IEnumerable<CardDefinition> Cards => Card == null ? [] : [Card];

    public override EventEffect ToRecord() => new GiveMedal(Card?.ToRecord() ?? throw new InvalidOperationException("A medal of a Map event has no Card."));
}
