using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// One planar quad of ground, corners in order <see cref="A"/>, <see cref="B"/>, <see cref="C"/>,
/// <see cref="D"/>. It splits into the triangles (A, B, C) and (A, C, D).
/// </summary>
public readonly record struct GroundQuad(Vector3 A, Vector3 B, Vector3 C, Vector3 D);
