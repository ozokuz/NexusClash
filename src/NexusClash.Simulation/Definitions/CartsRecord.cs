using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>The Carts of a Match mode that has roads and Depots: how they drive, what they carry, what they cost and how they break.</summary>
public sealed record CartsRecord
{
    /// <summary>How many Goods of one kind a Cart carries.</summary>
    public int Capacity { get; init; }

    /// <summary>How fast a Cart goes on a Dirt road, in metres a second; other roads change it (<see cref="RoadKindRecord.CartSpeed"/>).</summary>
    public float Speed { get; init; }

    public int MaxHp { get; init; }

    /// <summary>How many Carts each Side starts with, beside its HQ.</summary>
    public int StartingCarts { get; init; }

    /// <summary>The most Carts a Side may have, those its Cart Yards still have to make included.</summary>
    public int MaxPerSide { get; init; }

    /// <summary>The most lines a Side may draw.</summary>
    public int MaxLines { get; init; }

    /// <summary>How long it takes to load or unload a Cart.</summary>
    public float LoadSeconds { get; init; }

    /// <summary>How long a Cart waits for a full load at the start of its line before it leaves with what there is.</summary>
    public float FillSeconds { get; init; }

    /// <summary>How long a Cart stands still in a queue before it turns round, or pulls over when there is no other way.</summary>
    public float PatienceSeconds { get; init; }

    /// <summary>How long it takes one Worker to push a broken or abandoned Cart off the road.</summary>
    public float PushSeconds { get; init; }

    /// <summary>How long a right-of-way sign keeps a Cart waiting that has to give way, before it takes its turn like everybody else, in seconds.</summary>
    public float GiveWaySeconds { get; init; }

    /// <summary>How far, in metres, from a Cart the idle Workers stand who go and pull it.</summary>
    public float PullerReach { get; init; }

    /// <summary>How far a Cart drives until something breaks, in metres, on average.</summary>
    public float BreakMetres { get; init; }

    /// <summary>How long a line counts what it delivers before it starts again.</summary>
    public float CycleSeconds { get; init; }

    /// <summary>How long a crossing is remembered to have made Carts wait after the last one came through.</summary>
    public float CrossingMemorySeconds { get; init; }

    /// <summary>How far from its middle a Cart is hit, in metres.</summary>
    public float Radius { get; init; }

    /// <summary>How fast a Cart rolls beside the road, in metres a second.</summary>
    public float VergeSpeed { get; init; }

    /// <summary>How many places beside the road are looked at for a Cart that pulls over there.</summary>
    public int MostOnVerge { get; init; }

    /// <summary>How near a Worker has to be to take the shafts, in metres: from the verge into the middle of a road.</summary>
    public float ShaftReach { get; init; }

    /// <summary>How long a Cart waits after no Worker could get to it.</summary>
    public float NobodyComesSeconds { get; init; }

    /// <summary>How long a Cart waits after it found no way at all.</summary>
    public float NoWaySeconds { get; init; }

    /// <summary>By what share of <see cref="BreakMetres"/> a Cart may break sooner or later than that.</summary>
    public float BreakSpread { get; init; }

    /// <summary>How many half cells before a crossing with a sign a Cart that has right of way keeps the others out.</summary>
    public int GiveWayHalfCells { get; init; }

    /// <summary>How much the newest wait counts in the mean of a crossing.</summary>
    public float NewestWaitShare { get; init; }

    /// <summary>A Cart that stood for less says nothing about its road: it waits its turn.</summary>
    public float JamSeconds { get; init; }

    /// <summary>What a Cart Yard needs for one Cart.</summary>
    public GoodAmounts Price { get; init; } = [];

    /// <summary>How long a Cart Yard works on one Cart.</summary>
    public float BuildSeconds { get; init; }

    /// <summary>What a Cart Yard needs to mend a broken Cart.</summary>
    public GoodAmounts RepairPrice { get; init; } = [];

    /// <summary>How long it takes to mend one.</summary>
    public float RepairSeconds { get; init; }

    /// <summary>How the Carts of a line drive as a convoy; null in a mode without any.</summary>
    public ConvoyRecord? Convoy { get; init; }
}

/// <summary>Convoys: lines whose Carts leave together when the clock says so and come back together. The clock is the match's, the same for everyone.</summary>
public sealed record ConvoyRecord
{
    /// <summary>The most Carts one may have.</summary>
    public int MaxCarts { get; init; }

    /// <summary>How often one may leave, in seconds: the choices of its player.</summary>
    public ValueList<int> Departures { get; init; } = [];

    /// <summary>How fast it goes on any road at least, as <see cref="RoadKindRecord.CartSpeed"/>.</summary>
    public float RoadSpeed { get; init; }

    /// <summary>How far from their Cart those who escort it walk before they catch up, in metres.</summary>
    public float EscortReach { get; init; }
}
