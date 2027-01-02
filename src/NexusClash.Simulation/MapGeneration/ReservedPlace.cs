using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>For whom the places of one set are fair. Resources hold the numbers: append only.</summary>
public enum PlaceSharing
{
    /// <summary>One place, about as far from the nearest HQ of every Team.</summary>
    Everyone = 0,

    /// <summary>One place for each Side, nearer to its HQ than to a rival's, and as far from it as those of the others are from theirs.</summary>
    OnePerSide = 1,

    /// <summary>One place between each two Teams that are neighbours, about as far from both. Only with more than two Teams.</summary>
    OnePerPair = 2,
}

/// <summary>
/// Sets of places the Map generator keeps free for something (<see cref="MapGenerationRules.Reserved"/>): nothing else of the Map stands there, and what does go there is up to whoever asks the finished
/// Map for its <paramref name="Use"/>. Every length of a way is by ground.
/// </summary>
public sealed record PlaceSetRules
{
    /// <summary>What the places are for. Whoever uses them looks for this.</summary>
    public required DefinitionId Use { get; init; }

    public PlaceSharing Sharing { get; init; }

    /// <summary>How many sets are looked for. A Map may have fewer.</summary>
    public int Sets { get; init; }

    /// <summary>With how many a Map has enough. One with fewer is made again while there are tries to spare (<see cref="PlaceShortage"/>).</summary>
    public int LeastSets { get; init; }

    /// <summary>How many cells each place covers along x and along z.</summary>
    public int Cells { get; init; }

    /// <summary>How many cells of open, level ground stay free all round it.</summary>
    public int ClearCells { get; init; }

    /// <summary>By how much one way of a set may be shorter than another it has to match, in thousandths of the longer one.</summary>
    public int UnfairPerMille { get; init; }

    /// <summary>The shortest and longest a way to a place may be for those it is for, in thousandths of the shortest way between the HQs of two Teams.</summary>
    public int LeastWayPerMille { get; init; }

    /// <summary>See <see cref="LeastWayPerMille"/>.</summary>
    public int MostWayPerMille { get; init; }

    /// <summary>The least distance from the middle of one place to the middle of another, in metres.</summary>
    public int LeastSpacing { get; init; }

    /// <summary>True when something will stand on them that nobody can walk through. The Map then keeps <see cref="ClearCells"/> free of everything for good, so that there is always a way round.</summary>
    public bool IsClosed { get; init; }

    /// <summary>True for places that only get the ground left over once all else stands. The rest of the Map is as it would be without them.</summary>
    public bool IsLast { get; init; }

    /// <summary>True for a closed place that everybody shares: it must lie near the middle to be fair, so channels part round it (<see cref="ChannelLand.TryPart"/>).</summary>
    internal bool PartsChannels => IsClosed && !IsLast && Sharing == PlaceSharing.Everyone;

    /// <summary>True when a Map can be made with these numbers.</summary>
    public bool IsSound => System.Enum.IsDefined(Sharing) && Sets >= 1 && LeastSets >= 0 && LeastSets <= Sets && Cells >= 1 && ClearCells >= 0 && UnfairPerMille is >= 0 and < 1000
        && LeastWayPerMille >= 0 && MostWayPerMille > LeastWayPerMille && LeastSpacing >= 0 && (!IsClosed || ClearCells >= LeastRoundClosed);

    /// <summary>How many cells wide a way has to be for everybody to walk it.</summary>
    private const int LeastRoundClosed = 2;
}

/// <summary>A place the Map keeps free.</summary>
/// <param name="Use">What for (<see cref="PlaceSetRules.Use"/>).</param>
/// <param name="Set">Which places belong together: those with the same number, which no two sets of a Map share.</param>
/// <param name="For">The Sides it is fair for, in Seat order.</param>
/// <param name="Position">The middle of it on the ground.</param>
/// <param name="Size">X by Z, in metres.</param>
/// <param name="WayRound">How wide a way is kept free all round it, in metres, as nobody can walk through it; 0 for open ground.</param>
public sealed record ReservedPlace(DefinitionId Use, int Set, PlaceSharing Sharing, ValueList<SideId> For, Vector3 Position, Vector2 Size, float WayRound = 0f)
{
    internal NavFootprint Footprint => new(Position, Size);

    /// <summary>True when a footprint of these half-extents round <paramref name="center"/> would share ground with it.</summary>
    internal bool Overlaps(Vector3 center, float halfX, float halfZ) => PlacementPreview.FootprintsOverlap(center, halfX, halfZ, Position, Size);
}

/// <summary>How far a Map falls short of the places it should keep free: not at all, by closed ones only, by the closed ones that matter most, by some others, or by all there should be for one use.</summary>
public enum PlaceShortage
{
    None,
    Closed,
    FirstClosed,
    Some,
    All,
}
