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

    [ExportGroup("Small rules")]
    [Export] public float Radius { get; set; }
    [Export] public float VergeSpeed { get; set; }
    [Export] public int MostOnVerge { get; set; }
    [Export] public float ShaftReach { get; set; }
    [Export] public float NobodyComesSeconds { get; set; }
    [Export] public float NoWaySeconds { get; set; }
    [Export] public float BreakSpread { get; set; }
    [Export] public int GiveWayHalfCells { get; set; }
    [Export] public float NewestWaitShare { get; set; }
    [Export] public float JamSeconds { get; set; }

    /// <summary>Empty in a mode without convoys.</summary>
    [Export] public ConvoyDefinition? Convoy { get; set; }

    [ExportGroup("Tools")]
    /// <summary>How the build bar shows the tool that draws lines.</summary>
    [Export] public RoadToolDefinition? LineTool { get; set; }

    /// <summary>How the build bar shows the tool for right-of-way signs.</summary>
    [Export] public RoadToolDefinition? SignTool { get; set; }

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
        Radius = Radius,
        VergeSpeed = VergeSpeed,
        MostOnVerge = MostOnVerge,
        ShaftReach = ShaftReach,
        NobodyComesSeconds = NobodyComesSeconds,
        NoWaySeconds = NoWaySeconds,
        BreakSpread = BreakSpread,
        GiveWayHalfCells = GiveWayHalfCells,
        NewestWaitShare = NewestWaitShare,
        JamSeconds = JamSeconds,
        Convoy = Convoy?.ToRecord(),
    };
}
