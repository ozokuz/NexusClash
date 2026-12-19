
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>A rock or ridge whose box starts at the ground and covers its blocked cells exactly.</summary>
public readonly record struct GeneratedObstacle(Vector3 GroundCenter, Vector3 Size);
