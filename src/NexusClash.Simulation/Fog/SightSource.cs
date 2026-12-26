using System.Numerics;

namespace NexusClash.Simulation.Fog;

/// <summary>Something that sees: where its eyes are and how far, in metres, it sees.</summary>
public readonly record struct SightSource(Vector3 Position, float Range, int LevelsUp = 0);
