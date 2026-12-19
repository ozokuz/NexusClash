using Godot;
using NexusClash.Data;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Systems.Goods;

/// <summary>Presentation of a Good and the scene and yield of its Deposit, where applicable.</summary>
[GlobalClass]
public sealed partial class GoodDefinition : Resource
{
    [Export] public GoodType Type { get; set; }
    [Export] public string DisplayName { get; set; } = string.Empty;
    [Export] public string Use { get; set; } = string.Empty;
    [Export] public Texture2D? Icon { get; set; }
    [Export] public PackedScene? DepositScene { get; set; }
    [Export] public int DepositYield { get; set; }

    public GoodRecord ToRecord() => new() { Id = DefinitionIds.Of(Type), DepositYield = DepositYield };
}
