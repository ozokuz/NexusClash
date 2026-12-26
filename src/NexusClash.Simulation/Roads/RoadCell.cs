namespace NexusClash.Simulation.Roads;

/// <summary>What lies on a cell of the Build grid. Saved in state and sent in views: the numbers stay as they are.</summary>
public enum RoadKind : byte
{
    None = 0,
    Dirt = 1,
    Paved = 2,
    RailBed = 3,

    /// <summary>What wheels leave on open ground: worse than any road, and gone when nobody uses it.</summary>
    Track = 4,
}

/// <summary>The four sides of a cell that a road can lead to.</summary>
[System.Flags]
public enum RoadSides : byte
{
    None = 0,

    /// <summary>Towards -Z.</summary>
    North = 1,

    /// <summary>Towards +X.</summary>
    East = 2,

    /// <summary>Towards +Z.</summary>
    South = 4,

    /// <summary>Towards -X.</summary>
    West = 8,

    AlongX = East | West,
    AlongZ = North | South,
}

/// <summary>The road on one cell of the Build grid, in one byte.</summary>
/// <param name="Code">Its kind in the two lowest bits, then whether it is a crossing, then which way its rails run. A Track has a bit of its own and none of these.</param>
public readonly record struct RoadCell(byte Code)
{
    private const int CrossingBit = 4;
    private const int AlongXBit = 8;
    private const int TrackBit = 16;

    /// <summary>How many values <see cref="Code"/> can have.</summary>
    public const int Codes = TrackBit + 1;

    public RoadKind Kind => Code == TrackBit ? RoadKind.Track : (RoadKind)(Code & 3);

    /// <summary>True for Rail-bed that a road goes across: anybody can cross there.</summary>
    public bool IsCrossing => (Code & CrossingBit) != 0;

    /// <summary>True for a crossing whose rails run along X, so that its road runs along Z.</summary>
    public bool RailsAlongX => (Code & AlongXBit) != 0;

    /// <summary>True for what stands in everybody's way: Rail-bed without a crossing.</summary>
    public bool IsBarrier => Kind == RoadKind.RailBed && !IsCrossing;

    /// <summary>True where people walk: Tracks, Dirt, Paved and crossings.</summary>
    public bool IsForFeet => Code != 0 && !IsBarrier;

    public static RoadCell Of(RoadKind kind) => new(kind == RoadKind.Track ? (byte)TrackBit : (byte)kind);

    /// <summary>True when a road of <paramref name="kind"/> is better than this one and may take its place. Neither is Rail-bed.</summary>
    public bool IsWorseThan(RoadKind kind) => kind != RoadKind.Track && (Kind == RoadKind.Track || kind > Kind);

    public static RoadCell Crossing(bool railsAlongX) => new((byte)((int)RoadKind.RailBed | CrossingBit | (railsAlongX ? AlongXBit : 0)));
}

/// <summary>Which way roads lead from cell to cell. Everything here follows from the roads and the ground alone, so a view works it out as the match does.</summary>
public static class RoadLinks
{
    /// <summary>The four sides in a fixed order.</summary>
    public static System.ReadOnlySpan<RoadSides> Sides => [RoadSides.North, RoadSides.East, RoadSides.South, RoadSides.West];

    public static RoadSides Opposite(RoadSides side) => side switch
    {
        RoadSides.North => RoadSides.South,
        RoadSides.South => RoadSides.North,
        RoadSides.East => RoadSides.West,
        RoadSides.West => RoadSides.East,
        _ => RoadSides.None,
    };

    /// <summary>
    /// The sides on which one can drive on from <paramref name="cell"/>. Roads join each other, and so do Rail-beds. A Rail-bed joins a road
    /// only straight ahead of its end. A crossing joins rails one way and roads the other, and nobody turns on it.
    /// </summary>
    public static RoadSides Of(System.ReadOnlySpan<byte> codes, RoadCells cells, int cell)
    {
        RoadSides links = RoadSides.None;
        if (codes[cell] == 0)
        {
            return links;
        }

        foreach (RoadSides side in Sides)
        {
            int next = cells.Next(cell, side);
            if (next >= 0 && codes[next] != 0 && Joins(codes, cells, cell, side) && Joins(codes, cells, next, Opposite(side)))
            {
                links |= side;
            }
        }

        return links;
    }

    /// <summary>True where Carts have to take turns: three roads or more meet, or a road crosses rails.</summary>
    public static bool IsJunction(System.ReadOnlySpan<byte> codes, RoadCells cells, int cell) =>
        new RoadCell(codes[cell]).IsCrossing || System.Numerics.BitOperations.PopCount((uint)Of(codes, cells, cell)) >= 3;

    /// <summary>The sides on which more Rail-bed lies that <paramref name="cell"/>'s rails could run on to.</summary>
    public static RoadSides RailsBeside(System.ReadOnlySpan<byte> codes, RoadCells cells, int cell) => Beside(codes, cells, cell, isRail: true);

    /// <summary>The sides on which a Dirt or Paved road lies, or a crossing whose road leads here.</summary>
    public static RoadSides RoadsBeside(System.ReadOnlySpan<byte> codes, RoadCells cells, int cell) => Beside(codes, cells, cell, isRail: false);

    private static RoadSides Beside(System.ReadOnlySpan<byte> codes, RoadCells cells, int cell, bool isRail)
    {
        RoadSides found = RoadSides.None;
        foreach (RoadSides side in Sides)
        {
            int next = cells.Next(cell, side);
            if (next >= 0 && codes[next] != 0 && IsRailTowards(new RoadCell(codes[next]), side) == isRail)
            {
                found |= side;
            }
        }

        return found;
    }

    /// <summary>True when what <paramref name="cell"/> has to offer on <paramref name="side"/> is rails, false when it is a road.</summary>
    private static bool IsRailTowards(RoadCell cell, RoadSides side) =>
        cell.IsBarrier || (cell.IsCrossing && cell.RailsAlongX == ((side & RoadSides.AlongX) != 0));

    /// <summary>Half of a link: whether <paramref name="cell"/> leads out on <paramref name="side"/> to what lies there.</summary>
    private static bool Joins(System.ReadOnlySpan<byte> codes, RoadCells cells, int cell, RoadSides side)
    {
        RoadCell here = new(codes[cell]);
        RoadCell there = new(codes[cells.Next(cell, side)]);
        bool leavesByRail = IsRailTowards(here, side);
        bool entersByRail = IsRailTowards(there, side);
        if (leavesByRail == entersByRail)
        {
            return true;
        }

        if (!here.IsBarrier)
        {
            // The rails of a crossing go on as rails only; a road may lead to the end of a Rail-bed, which says so itself.
            return !leavesByRail;
        }

        RoadSides rails = RailsBeside(codes, cells, cell);
        return rails == RoadSides.None || rails == Opposite(side);
    }
}
