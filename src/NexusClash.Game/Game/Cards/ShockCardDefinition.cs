using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards;

/// <summary>Editor-authored: a card a shock plays when it hits. <see cref="ShockCardRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class ShockCardDefinition : Resource
{
    [Export] public CardDefinition? Card { get; set; }

    /// <summary>The ids of the Goods it is played on, once each; empty for a card on the whole world.</summary>
    [Export] public string[] Goods { get; set; } = [];

    public ShockCardRecord ToRecord() => new(Card?.ToRecord() ?? throw new InvalidOperationException("A shock has a line without a Card."), [.. Array.ConvertAll(Goods, good => new DefinitionId(good))]);
}
