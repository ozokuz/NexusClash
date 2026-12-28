using System.Numerics;

namespace NexusClash.Simulation.Fog;

/// <summary>Something that sees: where its eyes are and how far, in metres, it sees.</summary>
/// <param name="LevelsUp">How many Elevation levels above the ground there its eyes are.</param>
/// <param name="IsAloft">True for one in the air, which sees over woods and rock fields (<see cref="FillSight"/>).</param>
public readonly record struct SightSource(Vector3 Position, float Range, int LevelsUp = 0, bool IsAloft = false)
{
    /// <summary>How wide a Unit is to each side, for whoever looks back at it; 0 for anything else.</summary>
    public float Radius { get; init; }
}
