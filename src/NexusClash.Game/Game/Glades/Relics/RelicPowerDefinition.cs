using System.Collections.Generic;
using Godot;
using NexusClash.Cards;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;

namespace NexusClash.Glades.Relics;

/// <summary>Editor-authored: one thing a Relic does. Each kind is a script of its own beside this one, and its record says what it means.</summary>
[GlobalClass]
public abstract partial class RelicPowerDefinition : Resource
{
    /// <summary>The cards it plays.</summary>
    public virtual IEnumerable<CardDefinition> Cards => [];

    public abstract RelicPower ToRecord();
}
