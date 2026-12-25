using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Heroes;

/// <summary>What a Hero smelled of an enemy <paramref name="Side"/> (<see cref="DeliveryScent"/>): where most Goods went, and of which Good that was most.</summary>
public readonly record struct Scent(SideId Side, Vector3 Position, DefinitionId Good);
