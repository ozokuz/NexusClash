using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>A Pile the viewer sees now: how much of which Good is left in it, and for how long. One out of sight is not remembered.</summary>
public sealed record GroundPileView(EntityId Id, DefinitionId Good, Vector3 Position, int Amount, float SecondsLeft);
