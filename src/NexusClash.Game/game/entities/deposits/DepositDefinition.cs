using Godot;

namespace NexusClash.Entities.Deposits;

/// <summary>Scene and starting yield resolved from a Raw Good's definition.</summary>
internal readonly record struct DepositDefinition(PackedScene Scene, int Yield);
