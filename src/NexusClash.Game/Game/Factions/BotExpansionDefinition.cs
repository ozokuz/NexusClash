using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Factions;

/// <summary>Editor-authored factory a Bot adds more of after its opening.</summary>
[GlobalClass]
public sealed partial class BotExpansionDefinition : Resource
{
    /// <summary>The id of the factory.</summary>
    [Export] public string Building { get; set; } = string.Empty;

    /// <summary>The most of it the Bot has, Construction sites included.</summary>
    [Export] public int MaxCount { get; set; }

    /// <summary>What the Stockpile must hold before the Bot adds one, by Good id, besides its cost.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> MinStockpile { get; set; } = new();

    public BotExpansionRecord ToRecord() => new()
    {
        Building = new DefinitionId(Building),
        MaxCount = MaxCount,
        MinStockpile = AuthoredGoods.ToAmounts(MinStockpile),
    };
}
