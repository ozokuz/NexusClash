using System;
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

    public override System.Collections.Generic.IEnumerable<BurdenDefinition> Burdens => Relics;

    public override EventEffect ToRecord() => new HandOutRelic([.. Array.ConvertAll(Relics, relic => relic.ToRecord())]);
}
