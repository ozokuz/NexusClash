using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>A trade over the fence as one of the two Sides, or a Spectator, knows it.</summary>
/// <param name="Maker">The building that makes the Good, whose Side is paid.</param>
/// <param name="User">The building beside it that uses the Good, whose Side pays.</param>
/// <param name="OfferedBy">Which of the two offered it; the viewer itself for one nobody offered yet.</param>
public sealed record FenceView(EntityId Maker, EntityId User, DefinitionId Good, FenceState State, SideId OfferedBy);
