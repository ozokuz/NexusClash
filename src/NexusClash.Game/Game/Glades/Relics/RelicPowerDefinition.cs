using Godot;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades.Relics;

/// <summary>Editor-authored: one thing a Relic does. Each kind is a script of its own beside this one, and its record says what it means.</summary>
[GlobalClass]
public abstract partial class RelicPowerDefinition : Resource
{
    public abstract RelicPower ToRecord();
}
