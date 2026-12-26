using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Definitions;

/// <summary>The roads of a Match mode: what each kind costs and does, and the rules all of them share.</summary>
public sealed record RoadsRecord
{
    public RoadKindRecord Dirt { get; init; } = new();

    public RoadKindRecord Paved { get; init; } = new();

    public RoadKindRecord RailBed { get; init; } = new();

    /// <summary>What Carts leave on open ground; null in a mode where they never leave the road.</summary>
    public RoadKindRecord? Track { get; init; }

    /// <summary>What a crossing costs on top of the Rail-bed it lies in.</summary>
    public RoadPriceRecord Crossing { get; init; } = new();

    /// <summary>How long one Worker takes to tear up a cell of any road.</summary>
    public float TearUpSeconds { get; init; }

    /// <summary>How far from its footprint a road still leads to a building, in metres. Two buildings within twice that need none between them.</summary>
    public float DoorReach { get; init; }

    /// <summary>How far from the last cell a Worker looks for the next one to work on, in metres.</summary>
    public float WorkReach { get; init; }

    /// <summary>How often new Rail-bed starts to stand in the way, in seconds: all that was laid since then at once.</summary>
    public float RailBatchSeconds { get; init; }

    /// <summary>How close to the middle of a cell a Worker walks to work on it, in metres.</summary>
    public float StandReach { get; init; }

    /// <summary>The numbers of <paramref name="kind"/>.</summary>
    public RoadKindRecord Of(RoadKind kind) => kind switch
    {
        RoadKind.Dirt => Dirt,
        RoadKind.Paved => Paved,
        RoadKind.RailBed => RailBed,
        RoadKind.Track when Track != null => Track,
        _ => throw new System.ArgumentOutOfRangeException(nameof(kind), kind, "No road."),
    };
}

/// <summary>One kind of road.</summary>
public sealed record RoadKindRecord
{
    /// <summary>What it may be paid with: the first one the Side can pay is taken. None when it is free.</summary>
    public ValueList<RoadPriceRecord> Prices { get; init; } = [];

    /// <summary>How long one Worker takes to lay a cell; 0 for one that is there as soon as it is drawn.</summary>
    public float DigSeconds { get; init; }

    /// <summary>After how long without anybody on it a cell of it is gone; 0 for one that stays.</summary>
    public float LastsSeconds { get; init; }

    /// <summary>How fast a Unit on foot goes there, as a share of its speed on open ground.</summary>
    public float FootSpeed { get; init; } = 1f;

    /// <summary>How fast a Cart goes there, as a share of its speed on a Dirt road.</summary>
    public float CartSpeed { get; init; } = 1f;
}

/// <summary>A price for a number of road cells: they are paid together, and a last part of them in full.</summary>
public sealed record RoadPriceRecord
{
    public GoodAmounts Goods { get; init; } = [];

    /// <summary>For how many cells that pays.</summary>
    public int Cells { get; init; } = 1;

    /// <summary>What <paramref name="cells"/> laid by one Order cost.</summary>
    public GoodAmounts For(int cells) => Goods.Times(LotsFor(cells));

    /// <summary>What comes back when an Order that paid for <paramref name="cells"/> only lays <paramref name="left"/> of them.</summary>
    public GoodAmounts Back(int cells, int left) => Goods.Times(LotsFor(cells) - LotsFor(left));

    private int LotsFor(int cells) => cells <= 0 ? 0 : (cells + Cells - 1) / Cells;
}

/// <summary>How the Units of a Faction treat roads, in a Match mode that has them.</summary>
public sealed record FactionRoadsRecord
{
    /// <summary>How fast its Units go where no road is, as a share of their speed.</summary>
    public float OffRoadSpeed { get; init; } = 1f;

    /// <summary>True when its Units carry Goods from one building to another only where a road joins the two.</summary>
    public bool CarriesOnRoadsOnly { get; init; }

    /// <summary>True when its roads are there as soon as they are paid; else Workers lay them. Workers tear them up either way.</summary>
    public bool LaysAtOnce { get; init; }

    /// <summary>What a Dirt road costs it; null when that is what the Match mode says.</summary>
    public RoadPriceRecord? DirtPrice { get; init; }
}
