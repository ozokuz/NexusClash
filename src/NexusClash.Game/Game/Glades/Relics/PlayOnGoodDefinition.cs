using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Cards;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;

namespace NexusClash.Glades.Relics;

/// <summary>Editor-authored <see cref="PlayOnGood"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class PlayOnGoodDefinition : RelicPowerDefinition
{
    [Export] public CardDefinition? Card { get; set; }
    [Export] public int EverySeconds { get; set; } = 240;

    public override IEnumerable<CardDefinition> Cards => Card == null ? [] : [Card];

    public override RelicPower ToRecord() => new PlayOnGood(Card?.ToRecord() ?? throw new InvalidOperationException("A Relic has no Card."), EverySeconds);
}
