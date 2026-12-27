using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>A Deposit under the ground of square <paramref name="Cell"/> of the Map, which nobody sees or gathers at before it is dug open.</summary>
public sealed record BuriedDeposit(int Cell, DefinitionId Good, Vector3 Position, int Yield);
