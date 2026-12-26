using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Rivals' buildings help as good neighbours do, and their chimneys bother nobody.</summary>
[GlobalClass]
public sealed partial class WelcomeRivalNeighboursDefinition : CardEffectDefinition
{
    public override CardEffect ToRecord() => new WelcomeRivalNeighbours();
}
