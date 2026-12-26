using System.Collections.Generic;
using Godot;
using NexusClash.Cards;
using NexusClash.Simulation.Events;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored numbers of something a Map event brings when it closes; one class for each <see cref="EventEffect"/> of the simulation.</summary>
public abstract partial class EventEffectDefinition : Resource
{
    /// <summary>The cards it plays.</summary>
    public virtual IEnumerable<CardDefinition> Cards => [];

    /// <summary>Itself, and what it is made of when it only says when others happen.</summary>
    public virtual IEnumerable<EventEffectDefinition> WithParts() => [this];

    public abstract EventEffect ToRecord();
}
