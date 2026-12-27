using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;

namespace NexusClash.Glades.Ruins;

/// <summary>Editor-authored: what a Ruin changes where it stands. Each kind is a script of its own beside this one, and its record says what it means.</summary>
[GlobalClass]
public abstract partial class RuinDefinition : Resource
{
    public abstract RuinRecord ToRecord();
}
