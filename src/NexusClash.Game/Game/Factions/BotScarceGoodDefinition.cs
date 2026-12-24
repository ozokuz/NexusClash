using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Factions;

/// <summary>Editor-authored rule for when a Bot counts a Raw resource as scarce.</summary>
[GlobalClass]
public sealed partial class BotScarceGoodDefinition : Resource
{
    /// <summary>The id of the Raw resource.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    /// <summary>It is scarce while the Stockpile holds less of it than this.</summary>
    [Export] public int Below { get; set; }

    /// <summary>The id of a Good whose amount in the Stockpile is added to <see cref="Below"/>; empty for none.</summary>
    [Export] public string ComparedTo { get; set; } = string.Empty;

    /// <summary>The metres of walking it is worth to take another Worker to build instead of one gathering it.</summary>
    [Export] public float DonorPenalty { get; set; }

    public BotScarceGoodRecord ToRecord() => new()
    {
        Good = new DefinitionId(Good),
        Below = Below,
        ComparedTo = AuthoredGoods.ToOptionalId(ComparedTo),
        DonorPenalty = DonorPenalty,
    };
}
