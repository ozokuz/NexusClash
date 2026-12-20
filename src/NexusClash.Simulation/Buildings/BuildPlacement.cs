namespace NexusClash.Simulation.Buildings;

/// <summary>
/// Where a building stands on the Build grid (ADR 0014): <see cref="GridX"/> and <see cref="GridZ"/>
/// name the footprint's lowest cell once it is turned by <see cref="Rotation"/>.
/// </summary>
public readonly record struct BuildPlacement(int GridX, int GridZ, BuildRotation Rotation = BuildRotation.Deg0);
