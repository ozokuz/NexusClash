namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// A Map that is islands with nothing between them (<see cref="TimedLandRecord.Islands"/>). Every HQ has one and one is in the middle; those never fall. Smaller ones hang on a single bridge each and have a mark of their own,
/// from 1 up, as ground that can go for good. All bridges have one mark together, for a Storm to close them.
/// </summary>
public sealed record IslandsRecord
{
    /// <summary>How many islands can have a mark of their own beside that of the bridges.</summary>
    internal const int MostMarked = MapTerrain.MostMarks - 1;

    /// <summary>How far a small island reaches from its middle, in metres.</summary>
    public required float OuterRadius { get; init; }

    /// <summary>How many small islands there are at most. Every Side has one beside its own, and the rest hang on the one in the middle.</summary>
    public required int MostOuter { get; init; }

    /// <summary>How long a bridge to a small island is, and how far islands are apart at least, in metres.</summary>
    public required float Gap { get; init; }

    /// <summary>How far an island reaches from its middle that is there for something big, such as a Glade: one beside that of each HQ and one beside the middle, which never fall. 0 for none, in metres.</summary>
    public float SteadyRadius { get; init; }

    /// <summary>The mark of the bridges.</summary>
    public int BridgeMark => MapTerrain.MostMarks;

    /// <summary>The bridges as a mask.</summary>
    internal int Bridges => 1 << (BridgeMark - 1);

    /// <summary>True for the mark of a small island.</summary>
    public bool IsOuter(int mark) => mark > 0 && mark != BridgeMark;

    internal bool IsSound => OuterRadius >= 5f && MostOuter is >= 0 and <= MostMarked && Gap >= 3f && SteadyRadius >= 0f;
}
