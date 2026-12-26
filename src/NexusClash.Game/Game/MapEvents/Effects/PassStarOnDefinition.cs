using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Cards;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="PassStarOn"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class PassStarOnDefinition : EventEffectDefinition
{
    /// <summary>What the star does for whoever has it. How long is up to the card.</summary>
    [Export] public CardDefinition? Card { get; set; }
    [Export] public int Hands { get; set; } = 3;
    [Export] public int Price { get; set; }
    [Export] public int FallsPerMille { get; set; } = 1000;
    [Export] public int Fine { get; set; }

    public override IEnumerable<CardDefinition> Cards => Card == null ? [] : [Card];

    public override EventEffect ToRecord() => new PassStarOn(Card?.ToRecord() ?? throw new InvalidOperationException("A star that is passed on has no Card."), (int)Card.Seconds, Hands, Price, FallsPerMille, Fine);
}
