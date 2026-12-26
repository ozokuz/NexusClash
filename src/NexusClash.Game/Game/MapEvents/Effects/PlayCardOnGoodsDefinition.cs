using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Cards;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Events;

namespace NexusClash.MapEvents.Effects;

/// <summary>Plays a card on each Good the event was about.</summary>
[GlobalClass]
public sealed partial class PlayCardOnGoodsDefinition : EventEffectDefinition
{
    [Export] public CardDefinition? Card { get; set; }

    public override IEnumerable<CardDefinition> Cards => Card == null ? [] : [Card];

    public override EventEffect ToRecord() => new PlayCardOnGoods(Card?.ToRecord() ?? throw new InvalidOperationException("An effect of a Map event has no Card."));
}
