using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;

namespace NexusClash.MapEvents.Effects;

/// <summary>Does its parts again and again. <see cref="Repeat"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class RepeatDefinition : EventEffectDefinition
{
    [Export] public BeatKind On { get; set; }
    [Export] public int EverySeconds { get; set; }
    [Export] public int Times { get; set; }
    [Export] public EventEffectDefinition[] Parts { get; set; } = [];

    public override IEnumerable<EventEffectDefinition> WithParts() => Parts.SelectMany(part => part.WithParts()).Prepend(this);

    public override EventEffect ToRecord() => new Repeat(On, EverySeconds, Times, [.. Array.ConvertAll(Parts, part => part.ToRecord())]);
}
