using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Editor-authored numbers of one thing a card does; one class for each <see cref="CardEffect"/> of the simulation.</summary>
public abstract partial class CardEffectDefinition : Resource
{
    public abstract CardEffect ToRecord();
}
