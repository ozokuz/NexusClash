using System;
using Godot;
using NexusClash.Cards;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

/// <summary>Editor-authored rules of a Match mode for the shocks of its world, which are with the Environment. <see cref="ShocksRecord"/> has them in full.</summary>
[GlobalClass]
public sealed partial class ShocksDefinition : Resource
{
    [Export] public EventTimesDefinition? Times { get; set; }

    /// <summary>How many of a thousand shocks are hard.</summary>
    [Export] public int HardPerMille { get; set; }

    /// <summary>What it costs to read how strong the next one will be.</summary>
    [Export] public int ReadCredits { get; set; }

    /// <summary>How long before the Closing Bell the last one is over, in seconds.</summary>
    [Export] public int ClearBeforeBellSeconds { get; set; }

    /// <summary>What covers a building.</summary>
    [Export] public CardDefinition? Cover { get; set; }

    /// <summary>What covering costs, by Good id: one of these, not all.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> CoverPrices { get; set; } = new();

    public ShocksRecord ToRecord() => new()
    {
        Times = Times?.ToRecord() ?? throw new InvalidOperationException("The shocks have no Times."),
        HardPerMille = HardPerMille,
        ReadCredits = ReadCredits,
        ClearBeforeBellSeconds = ClearBeforeBellSeconds,
        Cover = Cover?.ToRecord() ?? throw new InvalidOperationException("The shocks have no Cover."),
        CoverPrices = [.. AuthoredGoods.ToAmounts(CoverPrices)],
    };
}
