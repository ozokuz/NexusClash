using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Animals walk from the Glade to the HQ of the winner. <see cref="LeadHome"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LeadHomeDefinition : EventEffectDefinition
{
    /// <summary>The id of the Unit that walks.</summary>
    [Export] public string Unit { get; set; } = string.Empty;
    [Export] public int Count { get; set; } = 1;

    /// <summary>How near to the HQ is home, in metres.</summary>
    [Export] public float HomeReach { get; set; } = 6f;

    /// <summary>How long after the one before each sets off.</summary>
    [Export] public float SecondsApart { get; set; } = 4f;

    /// <summary>What each of them brings there.</summary>
    [Export] public EventEffectDefinition[] AtHome { get; set; } = [];

    public override IEnumerable<EventEffectDefinition> WithParts() => AtHome.SelectMany(effect => effect.WithParts()).Prepend(this);

    public override EventEffect ToRecord() => new LeadHome(new DefinitionId(Unit), Count, HomeReach, SecondsApart, [.. Array.ConvertAll(AtHome, effect => effect.ToRecord())]);
}
