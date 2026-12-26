namespace NexusClash.Simulation.Units;

/// <summary>In what ring of a Map event a Unit stands.</summary>
internal enum RingKind
{
    None = 0,

    /// <summary>White stones, which protect it: it attacks nobody and nobody attacks it.</summary>
    WhiteStones = 1,

    /// <summary>An arena: only those in it attack it, and it attacks only them.</summary>
    Arena = 2,
}
