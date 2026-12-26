using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>A Market Post that is a port for all (<see cref="Definitions.OpenPorts"/>), for everybody who knows the building.</summary>
/// <param name="Reach">The radius of its circle in metres, in which nobody does harm.</param>
public sealed record PortView(EntityId Building, SideId Side, float Reach);
