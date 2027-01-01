using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Wildlife;

/// <summary>Editor-authored: what a group of animals does by itself. Each habit is a script of its own beside this one, and its record says what it means.</summary>
[GlobalClass]
public abstract partial class AnimalHabitDefinition : Resource
{
    public abstract AnimalHabit ToRecord();
}
