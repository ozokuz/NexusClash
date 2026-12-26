using Godot;
using NexusClash.Systems.Goods;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored Carts of a Match mode that has them. What each number means is in <see cref="CartsRecord"/>.</summary>
[GlobalClass]
public sealed partial class CartsDefinition : Resource
{
    [ExportGroup("Driving")]
    [Export] public int Capacity { get; set; }
    [Export] public float Speed { get; set; }
    [Export] public int MaxHp { get; set; }
    [Export] public float LoadSeconds { get; set; }
    [Export] public float FillSeconds { get; set; }
    [Export] public float PatienceSeconds { get; set; }
    [Export] public float PushSeconds { get; set; }
    [Export] public float GiveWaySeconds { get; set; }
    [Export] public float PullerReach { get; set; }

    [ExportGroup("How many")]
    [Export] public int StartingCarts { get; set; }
    [Export] public int MaxPerSide { get; set; }
    [Export] public int MaxLines { get; set; }

    [ExportGroup("Cart Yard")]
    [Export] public Godot.Collections.Dictionary<string, int> Price { get; set; } = new();
    [Export] public float BuildSeconds { get; set; }
    [Export] public float BreakMetres { get; set; }
    [Export] public Godot.Collections.Dictionary<string, int> RepairPrice { get; set; } = new();
    [Export] public float RepairSeconds { get; set; }

    [ExportGroup("Flow view")]
    [Export] public float CycleSeconds { get; set; }
    [Export] public float CrossingMemorySeconds { get; set; }

    public CartsRecord ToRecord() => new()
    {
        Capacity = Capacity,
        Speed = Speed,
        MaxHp = MaxHp,
        LoadSeconds = LoadSeconds,
        FillSeconds = FillSeconds,
        PatienceSeconds = PatienceSeconds,
        PushSeconds = PushSeconds,
        GiveWaySeconds = GiveWaySeconds,
        PullerReach = PullerReach,
        StartingCarts = StartingCarts,
        MaxPerSide = MaxPerSide,
        MaxLines = MaxLines,
        Price = AuthoredGoods.ToAmounts(Price),
        BuildSeconds = BuildSeconds,
        BreakMetres = BreakMetres,
        RepairPrice = AuthoredGoods.ToAmounts(RepairPrice),
        RepairSeconds = RepairSeconds,
        CycleSeconds = CycleSeconds,
        CrossingMemorySeconds = CrossingMemorySeconds,
    };
}
