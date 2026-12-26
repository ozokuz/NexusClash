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

    /// <summary>What a Cart Yard needs for one Cart.</summary>
    public GoodAmounts Price { get; init; } = [];

    /// <summary>How long a Cart Yard works on one Cart.</summary>
    public float BuildSeconds { get; init; }

    /// <summary>What a Cart Yard needs to mend a broken Cart.</summary>
    public GoodAmounts RepairPrice { get; init; } = [];

    /// <summary>How long it takes to mend one.</summary>
    public float RepairSeconds { get; init; }
}
