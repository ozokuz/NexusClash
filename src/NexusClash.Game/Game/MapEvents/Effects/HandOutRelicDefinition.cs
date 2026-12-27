using System;
using System.Linq;
using Godot;
using NexusClash.Glades;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="HandOutRelic"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class HandOutRelicDefinition : EventEffectDefinition
{
    [Export] public BurdenDefinition[] Relics { get; set; } = [];

    /// <summary>What the winner has when all of them were found.</summary>
    [Export] public EventEffectDefinition[] Otherwise { get; set; } = [];

    /// <summary>On when it comes on top of what a Choice is about.</summary>
    [Export] public bool IsExtra { get; set; }

    public override System.Collections.Generic.IEnumerable<EventEffectDefinition> WithParts() => Otherwise.SelectMany(part => part.WithParts()).Prepend(this);

    public override System.Collections.Generic.IEnumerable<BurdenDefinition> Burdens => Relics;

    public override System.Collections.Generic.IEnumerable<Cards.CardDefinition> Cards => Relics.SelectMany(relic => relic.Relic?.Powers ?? []).SelectMany(power => power.Cards);

    public override EventEffect ToRecord() => new HandOutRelic([.. Array.ConvertAll(Relics, relic => relic.ToRecord())]) { Otherwise = [.. Array.ConvertAll(Otherwise, part => part.ToRecord())], IsExtra = IsExtra };
}
