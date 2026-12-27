using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="StirSleeper"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class StirSleeperDefinition : EventEffectDefinition
{
    [Export] public int PerMille { get; set; } = 100;
    [Export] public int QuietPerMinute { get; set; }

    /// <summary>What happens to whoever wakes it.</summary>
    [Export] public EventEffectDefinition[] Woken { get; set; } = [];

    public override IEnumerable<EventEffectDefinition> WithParts() => Woken.SelectMany(part => part.WithParts()).Prepend(this);

    public override EventEffect ToRecord() => new StirSleeper(PerMille, QuietPerMinute, [.. Array.ConvertAll(Woken, part => part.ToRecord())]);
}
