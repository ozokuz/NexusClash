namespace NexusClash.Simulation.Navigation;

/// <summary>A navmesh tile by its column (<see cref="X"/>) and row (<see cref="Z"/>) in the tile grid.</summary>
public readonly record struct NavTile(int X, int Z);
