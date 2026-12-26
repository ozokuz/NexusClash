using NexusClash.Simulation.Power;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A building that drives others close to it by belts and shafts: while it works, each of them has all the power it wants without a Pylon, and when it stops they hang on their
/// Pylons again. It is no part of any network, so neither the main switch nor a surge reaches it. One with recipes works while its fire burns, any other until it is locked.
/// </summary>
public sealed record DriveRecord
{
    /// <summary>How far away a building may stand that it drives, in cells from edge to edge; 0 for one that touches it.</summary>
    public int ReachCells { get; init; }

    /// <summary>How many buildings it drives at most, the nearest first; 0 for as many as there are.</summary>
    public int MaxDriven { get; init; }

    /// <summary>What turns it, one of which has to be beside it; none for a building that stands anywhere.</summary>
    public ValueList<DriveSpotRecord> Spots { get; init; } = [];

    /// <summary>How close to that it has to stand, in cells from edge to edge.</summary>
    public int SpotReachCells { get; init; }

    /// <summary>What it does in a Storm unless it is locked; null for one that has no lock.</summary>
    public RunawayRecord? Runaway { get; init; }

    /// <summary>The pressure its player sets; null for one without.</summary>
    public PressureRecord? Pressure { get; init; }
}

/// <summary>Something that turns a drive: a Deposit of <paramref name="Beside"/> that has any left, or for none the upper edge of a Cliff.</summary>
public sealed record DriveSpotRecord(DriveSpot Kind, DefinitionId? Beside);

/// <summary>A drive that runs wild takes <paramref name="Damage"/> off itself and everything within <paramref name="Radius"/> metres of its edge, once in so many seconds.</summary>
public sealed record RunawayRecord(int EverySeconds, int Damage, float Radius);

/// <summary>
/// Pressure rises to the green part of the gauge by itself, and into the red when its player says so. Up there the drive burns its fuel faster, what it drives works faster, and each full
/// stretch of that may crack it. A crack can't be mended: a little later the building blows up as its recipe says (<see cref="FactoryRecipeRecord.BlastRadius"/>).
/// </summary>
/// <param name="RiseSeconds">From nothing to the end of the gauge.</param>
/// <param name="RedPercent">Where on the gauge the red begins.</param>
/// <param name="SpeedPercent">How fast everything goes there.</param>
/// <param name="CrackEverySeconds">After how long there it may crack, each time anew.</param>
/// <param name="CracksPerMille">How likely it does then.</param>
/// <param name="CrackSeconds">How long it holds after that.</param>
public sealed record PressureRecord(int RiseSeconds, int RedPercent, int SpeedPercent, int CrackEverySeconds, int CracksPerMille, int CrackSeconds);
