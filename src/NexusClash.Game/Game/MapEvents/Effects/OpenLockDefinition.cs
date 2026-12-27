using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="OpenLock"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class OpenLockDefinition : EventEffectDefinition
{
    [Export] public int Locks { get; set; } = 3;

    /// <summary>What whoever opens the last lock gets.</summary>
    [Export] public EventEffectDefinition[] Last { get; set; } = [];

    /// <summary>What the Side of each lock before it gets.</summary>
    [Export] public EventEffectDefinition[] Others { get; set; } = [];

    public override IEnumerable<EventEffectDefinition> WithParts() => Last.Concat(Others).SelectMany(part => part.WithParts()).Prepend(this);

    public override EventEffect ToRecord() => new OpenLock(Locks, [.. Array.ConvertAll(Last, part => part.ToRecord())], [.. Array.ConvertAll(Others, part => part.ToRecord())]);
}
