using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.World.Environments;

namespace NexusClash.Systems.Goods;

/// <summary>Presentation of a Good and the scene and yield of its Deposit, where applicable.</summary>
[GlobalClass]
public sealed partial class GoodDefinition : Resource
{
    /// <summary>The stable id costs, recipes and weapons name this Good by, in lowercase snake_case.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;
    [Export] public GoodStep Step { get; set; } = GoodStep.Faction;
    /// <summary>What it is for, in a sentence or two.</summary>
    [Export] public string Use { get; set; } = string.Empty;
    [Export] public Texture2D? Icon { get; set; }
    /// <summary>The colour of its Deposits on the Minimap and the Map preview.</summary>
    [Export] public Color MapColor { get; set; } = Colors.White;
    /// <summary>On to show its Deposits on the Minimap as an area where several stand close together, as a wood does, not each as a dot.</summary>
    [Export] public bool IsAreaOnMinimap { get; set; }
    /// <summary>The fill of a cargo bar holding it.</summary>
    [Export] public Color BarColor { get; set; } = Colors.White;
    /// <summary>What it is packed in where it is carried or stacked, in its <see cref="BarColor"/>.</summary>
    [Export] public ParcelKind Parcel { get; set; }
    [Export] public PackedScene? DepositScene { get; set; }
    [Export] public int DepositYield { get; set; }
    /// <summary>How high its Deposits reach over the ground, in metres, for Lightning; 0 for those that lie flat.</summary>
    [Export] public float DepositHeight { get; set; }
    /// <summary>What becomes of its Deposits in the Match modes where they grow; in the others all run out.</summary>
    [Export] public DepositKind DepositKind { get; set; }
    /// <summary>On when its Deposits come back young and have to grow up, in the Match modes where that counts.</summary>
    [Export] public bool GrowsUp { get; set; }
    /// <summary>The cover a grown Deposit of it gives while it stands.</summary>
    [Export] public CoverDefinition[] Covers { get; set; } = [];
    /// <summary>How much one of it adds to the Hoard of a Side that has one: 1 for a Good that is gathered or made in plenty, more for a scarce one.</summary>
    [Export] public int HoardWeight { get; set; } = 1;
    /// <summary>What one costs at the Exchange with <see cref="NormalShelf"/> of them there, in Credits; 0 for a Good that isn't traded.</summary>
    [Export] public int Price { get; set; }
    /// <summary>How many of it the Exchange has when nobody has traded, which its Shelf drifts back to. Unused without a <see cref="Price"/>.</summary>
    [Export] public int NormalShelf { get; set; }
    /// <summary>On for what a recipe leaves over that nobody asked for: Depots keep only some of it, and it can be dumped on a heap.</summary>
    [Export] public bool IsWaste { get; set; }
    /// <summary>On for what takes both hands or a Cart: nobody takes it along on the way to something else.</summary>
    [Export] public bool IsHeavy { get; set; }
    /// <summary>On for the one Good that says what papers are like. A match has one such for each technology instead of it.</summary>
    [Export] public bool IsPaper { get; set; }
    /// <summary>What a Pile of it looks like, a scene with a Pile at its root; null for the plain heap in its <see cref="BarColor"/>.</summary>
    [Export] public PackedScene? PileScene { get; set; }

    /// <summary><see cref="Id"/> as a definition id; throws when it is empty or malformed.</summary>
    public DefinitionId GoodId => new(Id);

    public GoodRecord ToRecord() => new() { Id = GoodId, DepositYield = DepositYield, DepositHeight = DepositHeight, DepositKind = DepositKind, GrowsUp = GrowsUp, Covers = CoverDefinition.ToRecords(Covers), HoardWeight = HoardWeight, Price = Price, NormalShelf = NormalShelf, IsWaste = IsWaste, IsHeavy = IsHeavy, IsPaper = IsPaper };
}
